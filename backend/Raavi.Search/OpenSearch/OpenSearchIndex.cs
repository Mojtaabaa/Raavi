using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Raavi.Application.Abstractions.Search;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Search.Text;

namespace Raavi.Search.OpenSearch;

/// <summary>
/// OpenSearch full-text index (ADR-013). Communicates with OpenSearch over its REST API — no SDK required.
/// Configuration: Raavi:Search:OpenSearch:Url (e.g. http://localhost:9200)
///                Raavi:Search:OpenSearch:Username  (optional)
///                Raavi:Search:OpenSearch:Password   (optional)
/// One index per tenant: raavi-wiki-{tenantId:n}.
/// </summary>
public sealed partial class OpenSearchIndex(IHttpClientFactory httpFactory, ITenantContext tenant, IConfiguration cfg, ILogger<OpenSearchIndex> logger)
    : IFullTextIndex
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "OpenSearch PUT failed {Status}: {Error}")]
    private partial void LogPutFailed(System.Net.HttpStatusCode status, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "OpenSearch DELETE failed {Status} for {ContentId}")]
    private partial void LogDeleteFailed(System.Net.HttpStatusCode status, Guid contentId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "OpenSearch search failed {Status}: {Error}")]
    private partial void LogSearchFailed(System.Net.HttpStatusCode status, string error);
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private string BaseUrl => cfg["Raavi:Search:OpenSearch:Url"]?.TrimEnd('/') ?? throw new InvalidOperationException("Raavi:Search:OpenSearch:Url is required.");

    private string IndexName => $"raavi-wiki-{tenant.Tenant.TenantId:n}";

    public async Task IndexAsync(Guid contentId, Guid spaceId, string spaceKey, string title, string body, CancellationToken ct)
    {
        var normalized = PersianTextNormalizer.Normalize(title + " " + body);
        var doc = new
        {
            content_id = contentId,
            space_id = spaceId,
            space_key = spaceKey,
            title,
            body = normalized,
        };
        var json = JsonSerializer.Serialize(doc, JsonOpts);
        var http = Client();
        var url = $"{BaseUrl}/{IndexName}/_doc/{contentId:N}";
        var resp = await http.PutAsync(url, new StringContent(json, Encoding.UTF8, "application/json"), ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            LogPutFailed(resp.StatusCode, err);
        }
    }

    public async Task RemoveAsync(Guid contentId, CancellationToken ct)
    {
        var http = Client();
        var url = $"{BaseUrl}/{IndexName}/_doc/{contentId:N}";
        var resp = await http.DeleteAsync(url, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode && resp.StatusCode != System.Net.HttpStatusCode.NotFound)
        {
            LogDeleteFailed(resp.StatusCode, contentId);
        }
    }

    public async Task<FullTextPage> SearchAsync(string query, IReadOnlyList<string> spaceKeys, int skip, int take, CancellationToken ct)
    {
        await EnsureIndexAsync(ct).ConfigureAwait(false);
        var normalized = PersianTextNormalizer.Normalize(query);
        var body = BuildQuery(normalized, spaceKeys, skip, take);
        var http = Client();
        var url = $"{BaseUrl}/{IndexName}/_search";
        var resp = await http.PostAsync(url, new StringContent(body, Encoding.UTF8, "application/json"), ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
        {
            var err = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            LogSearchFailed(resp.StatusCode, err);
            return new FullTextPage([], 0);
        }

        var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return ParseResponse(json);
    }

    private static string BuildQuery(string q, IReadOnlyList<string> spaceKeys, int skip, int take)
    {
        var filters = new JsonArray();
        if (spaceKeys.Count > 0)
        {
            var keys = new JsonArray();
            foreach (var k in spaceKeys)
            {
                keys.Add(JsonValue.Create(k));
            }

            filters.Add(new JsonObject { ["terms"] = new JsonObject { ["space_key"] = keys } });
        }

        JsonNode matchClause = new JsonObject
        {
            ["multi_match"] = new JsonObject
            {
                ["query"] = q,
                ["fields"] = new JsonArray(JsonValue.Create("title^3"), JsonValue.Create("body")),
                ["type"] = "best_fields",
                ["fuzziness"] = "AUTO",
            },
        };

        JsonNode queryNode = filters.Count > 0
            ? new JsonObject
            {
                ["bool"] = new JsonObject
                {
                    ["must"] = matchClause,
                    ["filter"] = filters,
                },
            }
            : matchClause;

        var request = new JsonObject
        {
            ["from"] = skip,
            ["size"] = take,
            ["query"] = queryNode,
            ["_source"] = new JsonArray(JsonValue.Create("content_id"), JsonValue.Create("space_id"), JsonValue.Create("title"), JsonValue.Create("space_key")),
            ["highlight"] = new JsonObject
            {
                ["fields"] = new JsonObject
                {
                    ["title"] = new JsonObject(),
                    ["body"] = new JsonObject { ["fragment_size"] = 150, ["number_of_fragments"] = 2 },
                },
            },
        };
        return request.ToJsonString();
    }

    private static FullTextPage ParseResponse(string json)
    {
        try
        {
            var doc = JsonNode.Parse(json)!;
            var total = doc["hits"]?["total"]?["value"]?.GetValue<int>() ?? 0;
            var hits = doc["hits"]?["hits"]?.AsArray() ?? [];
            var results = new List<FullTextHit>(hits.Count);
            foreach (var hit in hits)
            {
                var src = hit?["_source"];
                if (src is null)
                {
                    continue;
                }

                if (!Guid.TryParse(src["content_id"]?.GetValue<string>(), out var cid))
                {
                    continue;
                }

                _ = Guid.TryParse(src["space_id"]?.GetValue<string>(), out var sid);
                var title = src["title"]?.GetValue<string>() ?? string.Empty;
                var spaceKey = src["space_key"]?.GetValue<string>() ?? string.Empty;
                var score = hit?["_score"]?.GetValue<double>() ?? 0;
                results.Add(new FullTextHit(cid, sid, title, spaceKey, score));
            }

            return new FullTextPage(results, total);
        }
        catch (JsonException)
        {
            return new FullTextPage([], 0);
        }
    }

    private HttpClient Client()
    {
        var http = httpFactory.CreateClient("opensearch");
        http.BaseAddress = null;
        var user = cfg["Raavi:Search:OpenSearch:Username"];
        var pass = cfg["Raavi:Search:OpenSearch:Password"];
        if (user is { Length: > 0 } && pass is { Length: > 0 })
        {
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{pass}")));
        }

        return http;
    }

    private async Task EnsureIndexAsync(CancellationToken ct)
    {
        var http = Client();
        var checkResp = await http.SendAsync(new HttpRequestMessage(HttpMethod.Head, $"{BaseUrl}/{IndexName}"), ct).ConfigureAwait(false);
        if (checkResp.IsSuccessStatusCode)
        {
            return;
        }

        var mapping = """
            {
              "settings": { "analysis": { "analyzer": { "persian_standard": { "type": "standard" } } } },
              "mappings": {
                "properties": {
                  "content_id": { "type": "keyword" },
                  "space_id":   { "type": "keyword" },
                  "space_key":  { "type": "keyword" },
                  "title":      { "type": "text", "analyzer": "persian_standard" },
                  "body":       { "type": "text", "analyzer": "persian_standard" }
                }
              }
            }
            """;
        await http.PutAsync($"{BaseUrl}/{IndexName}", new StringContent(mapping, Encoding.UTF8, "application/json"), ct).ConfigureAwait(false);
    }
}
