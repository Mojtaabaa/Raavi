using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Content;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Application.Abstractions.Migration;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Application.Abstractions.Identity;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed class ConfluencePageSyncService(
    WikiDbContext db,
    PageService pages,
    IConfluencePageReader confluence,
    IContentImporter importer,
    IMigratedPageResolver migratedResolver,
    ICurrentUser current,
    IClock clock)
{
    private static readonly Error NotConfluencePage = new("confluence.not_linked", "This page is not linked to Confluence.", ErrorKind.NotFound);

    public async Task<Result<ConfluencePageLinkDto>> GetLinkAsync(Guid contentId, bool probeRemote, string? accessToken, CancellationToken ct)
    {
        var loaded = await pages.LoadAsync(contentId, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<ConfluencePageLinkDto>.Failure(loaded.Error!);
        }

        var node = loaded.Value!.Node;
        if (!IsConfluenceLinked(node))
        {
            return Result<ConfluencePageLinkDto>.Failure(NotConfluencePage);
        }

        var rights = loaded.Value.Rights;
        var importedLatest = await LatestImportedVersionAsync(contentId, ct).ConfigureAwait(false);
        var connection = await confluence.GetConnectionAsync(ct).ConfigureAwait(false);
        var hasWorkspaceToken = connection?.HasToken == true;
        int? remote = null;
        var remoteProbeFailed = false;
        if (probeRemote && hasWorkspaceToken)
        {
            var snap = await confluence.FetchBySourceContentIdAsync(node.SourceId!, accessToken, ct).ConfigureAwait(false);
            if (snap.IsSuccess)
            {
                remote = snap.Value!.VersionNumber;
            }
            else
            {
                remoteProbeFailed = true;
            }
        }

        var url = ResolveConfluenceViewUrl(connection?.BaseUrl, node.SourceId!, node.SourceUrl);

        var hasRemoteUpdate = remote is int r && (importedLatest is null || r > importedLatest);
        return Result<ConfluencePageLinkDto>.Success(new ConfluencePageLinkDto(
            node.SourceId!,
            node.SourceSystem!,
            url ?? string.Empty,
            importedLatest,
            remote,
            hasWorkspaceToken,
            hasWorkspaceToken && rights.CanEdit,
            hasRemoteUpdate,
            remoteProbeFailed));
    }

    public async Task<Result<ConfluencePageSyncResultDto>> SyncAsync(Guid contentId, string? accessToken, CancellationToken ct)
    {
        var loaded = await pages.LoadAsync(contentId, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<ConfluencePageSyncResultDto>.Failure(loaded.Error!);
        }

        var node = loaded.Value!.Node;
        if (!loaded.Value.Rights.CanEdit)
        {
            return Result<ConfluencePageSyncResultDto>.Failure(WikiErrors.Forbidden);
        }

        if (!IsConfluenceLinked(node))
        {
            return Result<ConfluencePageSyncResultDto>.Failure(NotConfluencePage);
        }

        var snap = await confluence.FetchBySourceContentIdAsync(node.SourceId!, accessToken, ct).ConfigureAwait(false);
        if (!snap.IsSuccess)
        {
            return Result<ConfluencePageSyncResultDto>.Failure(snap.Error!);
        }

        var have = await importer.ImportedVersionsAsync(node.SourceSystem!, node.SourceId!, ct).ConfigureAwait(false);
        if (have.Contains(snap.Value!.VersionNumber))
        {
            return Result<ConfluencePageSyncResultDto>.Success(
                new ConfluencePageSyncResultDto(false, 0, snap.Value.VersionNumber, snap.Value.Warnings));
        }

        var me = current.UserId;
        var now = clock.UtcNow;
        var imported = await importer.ImportPageAsync(
            new ImportPageRequest(
                node.SourceSystem!,
                node.SourceId!,
                node.SpaceId,
                ParentSourceId: null,
                node.Position,
                string.IsNullOrWhiteSpace(node.SourceUrl) ? snap.Value.ConfluenceUrl : node.SourceUrl,
                [
                    new ImportVersion(
                        snap.Value.VersionNumber,
                        snap.Value.Title,
                        snap.Value.BodyDocJson,
                        AuthorKey: null,
                        AuthorDisplayName: null,
                        AuthorUserId: me,
                        now,
                        "Updated from Confluence"),
                ],
                Labels: [],
                me),
            ct).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(snap.Value.ConfluenceUrl) && node.SourceUrl != snap.Value.ConfluenceUrl)
        {
            node.UpdateSourceUrl(snap.Value.ConfluenceUrl, now);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        return Result<ConfluencePageSyncResultDto>.Success(
            new ConfluencePageSyncResultDto(true, imported.VersionsImported, snap.Value.VersionNumber, snap.Value.Warnings));
    }

    public async Task<Result<MigratedPageInfo>> ResolveByUrlAsync(string pageUrl, string? accessToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(pageUrl))
        {
            return Result<MigratedPageInfo>.Failure(new Error("confluence.url_invalid", "A Confluence page URL is required.", ErrorKind.Validation));
        }

        var snap = await confluence.FetchSnapshotFromUrlAsync(pageUrl.Trim(), accessToken, ct).ConfigureAwait(false);
        if (!snap.IsSuccess)
        {
            return Result<MigratedPageInfo>.Failure(snap.Error!);
        }

        var sourceSystem = await ResolveSourceSystemForContentIdAsync(snap.Value!.SourceContentId, ct).ConfigureAwait(false);
        if (sourceSystem is null)
        {
            return Result<MigratedPageInfo>.Failure(new Error("confluence.page_not_migrated", "No Raavi page is linked to this Confluence page.", ErrorKind.NotFound));
        }

        return await migratedResolver.ResolveBySourceAsync(sourceSystem, snap.Value.SourceContentId, ct).ConfigureAwait(false);
    }

    private async Task<string?> ResolveSourceSystemForContentIdAsync(string sourceContentId, CancellationToken ct)
    {
        var workspace = await confluence.GetWorkspaceSourceSystemAsync(ct).ConfigureAwait(false);
        if (workspace is not null)
        {
            var hit = await db.Nodes.AsNoTracking()
                .AnyAsync(n => n.SourceSystem == workspace && n.SourceId == sourceContentId && n.ContentType == PageContentProvider.Type, ct).ConfigureAwait(false);
            if (hit)
            {
                return workspace;
            }
        }

        return await db.Nodes.AsNoTracking()
            .Where(n => n.SourceId == sourceContentId && n.SourceSystem != null && n.SourceSystem.StartsWith("confluence:") && n.ContentType == PageContentProvider.Type)
            .Select(n => n.SourceSystem)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
    }

    private async Task<int?> LatestImportedVersionAsync(Guid contentId, CancellationToken ct)
    {
        var ids = await db.PageVersions.AsNoTracking()
            .Where(v => v.ContentId == contentId && v.SourceVersionIdentifier != null)
            .Select(v => v.SourceVersionIdentifier!)
            .ToListAsync(ct).ConfigureAwait(false);
        var max = ids.Select(i => int.TryParse(i, out var n) ? n : 0).Where(n => n > 0).DefaultIfEmpty().Max();
        return max > 0 ? max : null;
    }

    private static bool IsConfluenceLinked(ContentNode node) =>
        node.SourceId is { Length: > 0 } && node.SourceSystem?.StartsWith("confluence:", StringComparison.Ordinal) == true;

    private static string? ResolveConfluenceViewUrl(string? connectionBaseUrl, string sourceContentId, string? storedUrl)
    {
        if (!string.IsNullOrWhiteSpace(connectionBaseUrl)
            && Uri.TryCreate(connectionBaseUrl.Trim(), UriKind.Absolute, out var baseUri))
        {
            return $"{baseUri.AbsoluteUri.TrimEnd('/')}/pages/viewpage.action?pageId={Uri.EscapeDataString(sourceContentId)}";
        }

        if (!string.IsNullOrWhiteSpace(storedUrl))
        {
            return storedUrl;
        }

        return null;
    }
}