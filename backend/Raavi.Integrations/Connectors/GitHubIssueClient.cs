using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Common;
using Raavi.Integrations.Persistence;
using Raavi.Integrations.Webhooks;

namespace Raavi.Integrations.Connectors;

public sealed record GitHubCreateIssueRequest(string Title, string? Body, IReadOnlyList<string>? Labels);

public sealed record GitHubAddCommentRequest(string Body);

public sealed record GitHubIssueDto(long Number, string Title, string State, string Url, string? Body);

public sealed record GitHubCommentDto(long Id, string Url);

/// <summary>
/// Write operations for GitHub issues and pull request comments (Phase 13a write extension, ADR-043).
/// Uses the same connector token and SSRF policy as <see cref="IssueLookupService"/> (read path).
/// Supports both github.com and GitHub Enterprise Server (api base configured as connector BaseUrl).
/// </summary>
public sealed class GitHubIssueClient(
    IHttpClientFactory clients,
    ConnectorHostPolicy policy,
    IDataProtectionProvider protection,
    IOptions<IntegrationsOptions> options,
    ITenantContext tenant)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public async Task<Result<GitHubIssueDto>> CreateIssueAsync(
        IssueConnector connector,
        string owner, string repo,
        GitHubCreateIssueRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsValidSegment(owner) || !IsValidSegment(repo))
        {
            return Result<GitHubIssueDto>.Failure(IssueLookupService.ReferenceInvalid);
        }

        var payload = new Dictionary<string, object?> { ["title"] = request.Title.Trim() };
        if (!string.IsNullOrWhiteSpace(request.Body))
        {
            payload["body"] = request.Body;
        }

        if (request.Labels is { Count: > 0 })
        {
            payload["labels"] = request.Labels;
        }

        var path = $"repos/{owner}/{repo}/issues";
        var raw = await SendAsync(connector, HttpMethod.Post, path, JsonSerializer.Serialize(payload), ct).ConfigureAwait(false);
        return raw.IsSuccess ? ParseIssue(raw.Value) : Result<GitHubIssueDto>.Failure(raw.Error!);
    }

    public async Task<Result<GitHubCommentDto>> AddCommentAsync(
        IssueConnector connector,
        string owner, string repo, int number,
        GitHubAddCommentRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsValidSegment(owner) || !IsValidSegment(repo) || number < 1)
        {
            return Result<GitHubCommentDto>.Failure(IssueLookupService.ReferenceInvalid);
        }

        var payload = JsonSerializer.Serialize(new { body = request.Body.Trim() });
        var path = $"repos/{owner}/{repo}/issues/{number}/comments";
        var raw = await SendAsync(connector, HttpMethod.Post, path, payload, ct).ConfigureAwait(false);
        if (!raw.IsSuccess)
        {
            return Result<GitHubCommentDto>.Failure(raw.Error!);
        }

        try
        {
            using var doc = JsonDocument.Parse(raw.Value);
            var id = doc.RootElement.TryGetProperty("id", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0L;
            var url = doc.RootElement.TryGetProperty("html_url", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString() ?? string.Empty : string.Empty;
            return Result<GitHubCommentDto>.Success(new GitHubCommentDto(id, url));
        }
        catch (JsonException)
        {
            return Result<GitHubCommentDto>.Failure(IssueLookupService.BadResponse);
        }
    }

    private static Result<GitHubIssueDto> ParseIssue(string raw)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            var number = root.TryGetProperty("number", out var n) && n.ValueKind == JsonValueKind.Number ? n.GetInt64() : 0L;
            var title = Str(root, "title") ?? string.Empty;
            var state = Str(root, "state") ?? "open";
            var url = Str(root, "html_url") ?? string.Empty;
            var body = Str(root, "body");
            return Result<GitHubIssueDto>.Success(new GitHubIssueDto(number, title, state, url, body));
        }
        catch (JsonException)
        {
            return Result<GitHubIssueDto>.Failure(IssueLookupService.BadResponse);
        }
    }

    private async Task<Result<string>> SendAsync(IssueConnector connector, HttpMethod method, string path, string jsonBody, CancellationToken ct)
    {
        if (connector.Kind != IssueConnectorKind.GitHub)
        {
            return Result<string>.Failure(new Error("github.connector_kind", "Only a GitHub connector can perform this operation.", ErrorKind.Validation));
        }

        if (!connector.Enabled)
        {
            return Result<string>.Failure(IssueLookupService.Disabled);
        }

        if (policy.TryValidate(connector.BaseUrl, out _) is null)
        {
            return Result<string>.Failure(IssueLookupService.Unreachable);
        }

        string? token = null;
        if (connector.ProtectedToken is not null)
        {
            try
            {
                token = protection.CreateProtector(IssueConnectorService.ProtectorPurpose(tenant.Tenant.TenantId)).Unprotect(connector.ProtectedToken);
            }
            catch (CryptographicException)
            {
                return Result<string>.Failure(IssueLookupService.Denied);
            }
        }

        if (token is null)
        {
            return Result<string>.Failure(new Error("github.token_required", "Creating GitHub issues requires a connector access token (classic PAT or fine-grained PAT).", ErrorKind.Validation));
        }

        using var request = new HttpRequestMessage(method, new Uri(connector.BaseUrl.TrimEnd('/') + "/" + path.TrimStart('/')));
        request.Headers.TryAddWithoutValidation("User-Agent", "Raavi-Connectors/1");
        request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
        request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.Value.TimeoutSeconds, 1, 60)));
        try
        {
            using var response = await clients.CreateClient(ConnectorHttp.ClientName).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
            var status = (int)response.StatusCode;
            if (status == 404)
            {
                return Result<string>.Failure(IssueLookupService.IssueNotFound);
            }

            if (status is 401 or 403)
            {
                return Result<string>.Failure(IssueLookupService.Denied);
            }

            if (status == 429)
            {
                return Result<string>.Failure(IssueLookupService.Limited);
            }

            if (status is < 200 or >= 300)
            {
                return Result<string>.Failure(IssueLookupService.Unreachable);
            }

            var body = await ReadLimitedAsync(response, cts.Token).ConfigureAwait(false);
            return body is null ? Result<string>.Failure(IssueLookupService.BadResponse) : Result<string>.Success(Encoding.UTF8.GetString(body));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Result<string>.Failure(IssueLookupService.Unreachable);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            _ = ex;
            return Result<string>.Failure(IssueLookupService.Unreachable);
        }
    }

    private static async Task<byte[]?> ReadLimitedAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.Content.Headers.ContentLength > IssueLookupService.MaxResponseBytes)
        {
            return null;
        }
        var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            using var ms = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                if (ms.Length + read > IssueLookupService.MaxResponseBytes)
                {
                    return null;
                }
                ms.Write(buffer, 0, read);
            }
            return ms.ToArray();
        }
    }

    private static bool IsValidSegment(string s)
    {
        if (string.IsNullOrWhiteSpace(s) || s.Length > 100)
        {
            return false;
        }
        return !s.Contains('/') && !s.Contains('\0') && s is not "." and not "..";
    }

    private static string? Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
