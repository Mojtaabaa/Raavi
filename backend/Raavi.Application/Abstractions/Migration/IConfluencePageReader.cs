using Raavi.Application.Common;

namespace Raavi.Application.Abstractions.Migration;

/// <summary>Read-only fetch of one Confluence page's current body for editor/create flows (ADR-025). Implemented by Raavi.Migration.</summary>
public interface IConfluencePageReader
{
    /// <summary>Workspace default Confluence base URL when configured (no token).</summary>
    Task<ConfluenceConnectionInfo?> GetConnectionAsync(CancellationToken cancellationToken);

    /// <summary>Fetch and convert the page at <paramref name="pageUrl"/> using the optional one-time token or the stored workspace token.</summary>
    Task<Result<ConfluencePageImportResult>> FetchPageAsync(string pageUrl, string? accessToken, CancellationToken cancellationToken);

    /// <summary>Fetch the current Confluence version of a known source content id (workspace connection required).</summary>
    Task<Result<ConfluencePageSnapshot>> FetchBySourceContentIdAsync(string sourceContentId, string? accessToken, CancellationToken cancellationToken);

    /// <summary>Fetch and convert the page at <paramref name="pageUrl"/> (includes source content id and version).</summary>
    Task<Result<ConfluencePageSnapshot>> FetchSnapshotFromUrlAsync(string pageUrl, string? accessToken, CancellationToken cancellationToken);

    /// <summary>Source system key for the workspace connection, e.g. <c>confluence:ab12cd34ef56</c>, or null when not configured.</summary>
    Task<string?> GetWorkspaceSourceSystemAsync(CancellationToken cancellationToken);

    /// <summary>Admin: workspace Confluence base URL and whether a token is stored (token is never returned).</summary>
    Task<Result<ConfluenceConnectionAdmin>> GetConnectionAdminAsync(CancellationToken cancellationToken);

    /// <summary>Admin: set or update the workspace connection; omit <paramref name="token"/> to keep the stored token.</summary>
    Task<Result<ConfluenceConnectionAdmin>> UpdateConnectionAdminAsync(string? url, string? token, CancellationToken cancellationToken);
}

public sealed record ConfluenceConnectionInfo(string BaseUrl, bool HasToken);

public sealed record ConfluenceConnectionAdmin(
    string BaseUrl,
    bool HasToken,
    DateTimeOffset? LastDeltaSyncAt = null,
    IReadOnlyList<string>? SyncSpaces = null,
    IReadOnlyDictionary<string, string>? SyncKeyMap = null);

public sealed record ConfluencePageImportResult(string Title, string BodyDocJson, IReadOnlyList<string> Warnings);

public sealed record ConfluencePageSnapshot(
    string SourceContentId,
    string SpaceKey,
    string Title,
    string BodyDocJson,
    int VersionNumber,
    string ConfluenceUrl,
    IReadOnlyList<string> Warnings);