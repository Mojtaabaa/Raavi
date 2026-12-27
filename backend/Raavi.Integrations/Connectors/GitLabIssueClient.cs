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

public sealed record GitLabCreateIssueRequest(string Title, string? Description, IReadOnlyList<string>? Labels);

public sealed record GitLabAddNoteRequest(string Body);

public sealed record GitLabIssueDto(long Iid, string Title, string State, string Url);

public sealed record GitLabNoteDto(long Id, string Body);

/// <summary>
/// Write operations for GitLab issues and notes (Phase 13a write extension, ADR-043).
/// Uses the same connector token and SSRF policy as <see cref="IssueLookupService"/>.
/// Supports both gitlab.com and self-hosted GitLab instances.
/// </summary>
public sealed class GitLabIssueClient(
    IHttpClientFactory clients,
    ConnectorHostPolicy policy,
    IDataProtectionProvider protection,
    IOptions<IntegrationsOptions> options,
    ITenantContext tenant)
{
    public async Task<Result<GitLabIssueDto>> CreateIssueAsync(
        IssueConnector connector,
        string projectPath,
        GitLabCreateIssueRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsValidProjectPath(projectPath))
        {
            return Result<GitLabIssueDto>.Failure(IssueLookupService.ReferenceInvalid);
        }

        var payload = new Dictionary<string, object?> { ["title"] = request.Title.Trim() };
        if (!string.IsNullOrWhiteSpace(request.Description))
        {
            payload["description"] = request.Description;
        }

        if (request.Labels is { Count: > 0 })
        {
            payload["labels"] = string.Join(",", request.Labels);
        }

        var path = $"api/v4/projects/{Uri.EscapeDataString(projectPath)}/issues";
        var raw = await SendAsync(connector, HttpMethod.Post, path, JsonSerializer.Serialize(payload), ct).ConfigureAwait(false);
        if (!raw.IsSuccess)
        {
            return Result<GitLabIssueDto>.Failure(raw.Error!);
        }

        try
        {
            using var doc = JsonDocument.Parse(raw.Value);
            var root = doc.RootElement;
            var iid = root.TryGetProperty("iid", out var i) && i.ValueKind == JsonValueKind.Number ? i.GetInt64() : 0L;
            var title = Str(root, "title") ?? string.Empty;
            var state = Str(root, "state") ?? "opened";
            var url = Str(root, "web_url") ?? string.Empty;
            return Result<GitLabIssueDto>.Success(new GitLabIssueDto(iid, title, state, url));
        }
        catch (JsonException)
        {
            return Result<GitLabIssueDto>.Failure(IssueLookupService.BadResponse);
        }
    }

    public async Task<Result<GitLabNoteDto>> AddNoteAsync(
        IssueConnector connector,
        string projectPath, int iid,
        GitLabAddNoteRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!IsValidProjectPath(projectPath) || iid < 1)
        {
            return Result<GitLabNoteDto>.Failure(IssueLookupService.ReferenceInvalid);
        }

        var payload = JsonSerializer.Serialize(new { body = request.Body.Trim() });
        var path = $"api/v4/projects/{Uri.EscapeDataString(projectPath)}/issues/{iid}/notes";
        var raw = await SendAsync(connector, HttpMethod.Post, path, payload, ct).ConfigureAwait(false);
        if (!raw.IsSuccess)
        {
            return Result<GitLabNoteDto>.Failure(raw.Error!);
        }

        try
        {
            using var doc = JsonDocument.Parse(raw.Value);
            var id = doc.RootElement.TryGetProperty("id", out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0L;
            var body = Str(doc.RootElement, "body") ?? string.Empty;
            return Result<GitLabNoteDto>.Success(new GitLabNoteDto(id, body));
        }
        catch (JsonException)
        {
            return Result<GitLabNoteDto>.Failure(IssueLookupService.BadResponse);
        }
    }

    private async Task<Result<string>> SendAsync(IssueConnector connector, HttpMethod method, string path, string jsonBody, CancellationToken ct)
    {
        if (connector.Kind != IssueConnectorKind.GitLab)
        {
            return Result<string>.Failure(new Error("gitlab.connector_kind", "Only a GitLab connector can perform this operation.", ErrorKind.Validation));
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
            return Result<string>.Failure(new Error("gitlab.token_required", "Creating GitLab issues requires a connector access token (project/personal access token with api scope).", ErrorKind.Validation));
        }

        using var req = new HttpRequestMessage(method, new Uri(connector.BaseUrl.TrimEnd('/') + "/" + path.TrimStart('/')));
        req.Headers.TryAddWithoutValidation("User-Agent", "Raavi-Connectors/1");
        req.Headers.TryAddWithoutValidation("Accept", "application/json");
        req.Headers.TryAddWithoutValidation("PRIVATE-TOKEN", token);
        req.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.Value.TimeoutSeconds, 1, 60)));
        try
        {
            using var response = await clients.CreateClient(ConnectorHttp.ClientName).SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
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

    private static bool IsValidProjectPath(string s)
    {
        if (string.IsNullOrWhiteSpace(s) || s.Length > 300)
        {
            return false;
        }
        return s.Split('/').All(seg => seg.Length > 0 && seg is not "." and not ".." && !seg.Contains('\0'));
    }

    private static string? Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
