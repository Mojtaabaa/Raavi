using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Editor;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record ShareLinkDto(Guid Id, Guid ContentId, DateTimeOffset ExpiresAt, bool AllowComment, DateTimeOffset CreatedAt, bool Active);

public sealed record CreateShareLinkRequest(DateTimeOffset ExpiresAt, bool AllowComment);

public sealed record CreateShareLinkResult(ShareLinkDto Link, string Token);

public sealed record ShareLinkPageDto(Guid Id, string Title, JsonElement? Body, bool AllowComment, DateTimeOffset ExpiresAt);

public sealed class ShareLinkService(
    WikiDbContext db,
    WikiAuthorizer authz,
    ContentProviderRegistry providers,
    ITenantSettingsReader settings,
    ICurrentUser current,
    IClock clock)
{
    private static readonly Error Disabled = new("share.disabled", "Share links are disabled for this workspace.", ErrorKind.Forbidden);
    private static readonly Error NotFound = new("share.not_found", "Share link not found.", ErrorKind.NotFound);

    public async Task<Result<IReadOnlyList<ShareLinkDto>>> ListAsync(Guid contentId, CancellationToken ct)
    {
        var loaded = await LoadForAdminAsync(contentId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<ShareLinkDto>>.Failure(loaded.Error!);
        }

        var now = clock.UtcNow;
        var rows = await db.ShareLinks.AsNoTracking().Where(l => l.ContentId == contentId).OrderByDescending(l => l.CreatedAt).ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<ShareLinkDto>>.Success(rows.Select(l => ToDto(l, now)).ToList());
    }

    public async Task<Result<CreateShareLinkResult>> CreateAsync(Guid contentId, CreateShareLinkRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await settings.AllowShareLinksAsync(ct).ConfigureAwait(false))
        {
            return Result<CreateShareLinkResult>.Failure(Disabled);
        }

        var loaded = await LoadForAdminAsync(contentId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<CreateShareLinkResult>.Failure(loaded.Error!);
        }

        if (loaded.Value.Node.Status != ContentStatus.Current)
        {
            return Result<CreateShareLinkResult>.Failure(new Error("share.not_published", "Only published pages can be shared.", ErrorKind.Validation));
        }

        try
        {
            var (link, token) = ContentShareLink.Create(contentId, request.ExpiresAt, request.AllowComment, current.UserId, clock.UtcNow);
            db.ShareLinks.Add(link);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return Result<CreateShareLinkResult>.Success(new CreateShareLinkResult(ToDto(link, clock.UtcNow), token));
        }
        catch (DomainException ex)
        {
            return Result<CreateShareLinkResult>.Failure(new Error(ex.Code, ex.Message));
        }
    }

    public async Task<Result> DeleteAsync(Guid contentId, Guid linkId, CancellationToken ct)
    {
        var loaded = await LoadForAdminAsync(contentId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result.Failure(loaded.Error!);
        }

        var link = await db.ShareLinks.FirstOrDefaultAsync(l => l.Id == linkId && l.ContentId == contentId, ct).ConfigureAwait(false);
        if (link is null)
        {
            return Result.Failure(NotFound);
        }

        link.Revoke(clock.UtcNow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<ShareLinkPageDto>> ResolveTokenAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return Result<ShareLinkPageDto>.Failure(NotFound);
        }

        if (!await settings.AllowShareLinksAsync(ct).ConfigureAwait(false))
        {
            return Result<ShareLinkPageDto>.Failure(NotFound);
        }

        var hash = ContentShareLink.TokenHashOf(token.Trim());
        var link = await db.ShareLinks.AsNoTracking().FirstOrDefaultAsync(l => l.TokenHash == hash, ct).ConfigureAwait(false);
        var now = clock.UtcNow;
        if (link is null || !link.IsActive(now))
        {
            return Result<ShareLinkPageDto>.Failure(NotFound);
        }

        var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == link.ContentId, ct).ConfigureAwait(false);
        if (node is null || node.Status != ContentStatus.Current || node.CurrentVersionId is not { } versionId)
        {
            return Result<ShareLinkPageDto>.Failure(NotFound);
        }

        var version = await db.PageVersions.AsNoTracking()
            .Where(v => v.Id == versionId)
            .Select(v => new { v.ContentJson, v.Title })
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);
        if (version is null)
        {
            return Result<ShareLinkPageDto>.Failure(NotFound);
        }

        JsonElement? body = null;
        var parsed = RaaviDocument.Parse(version.ContentJson);
        var envelope = new JsonObject
        {
            ["schema"] = RaaviDocument.SchemaName,
            ["schemaVersion"] = RaaviDocument.CurrentSchemaVersion,
            ["doc"] = parsed.Doc.DeepClone(),
        };
        using var doc = JsonDocument.Parse(envelope.ToJsonString());
        body = doc.RootElement.Clone();
        return Result<ShareLinkPageDto>.Success(new ShareLinkPageDto(node.Id, node.Title, body, link.AllowComment, link.ExpiresAt));
    }

    public async Task RevokeForContentAsync(Guid contentId, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var active = await db.ShareLinks.Where(l => l.ContentId == contentId && l.RevokedAt == null).ToListAsync(ct).ConfigureAwait(false);
        if (active.Count == 0)
        {
            return;
        }

        foreach (var link in active)
        {
            link.Revoke(now);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private static ShareLinkDto ToDto(ContentShareLink l, DateTimeOffset now) =>
        new(l.Id, l.ContentId, l.ExpiresAt, l.AllowComment, l.CreatedAt, l.IsActive(now));

    private async Task<Result<LoadedContent>> LoadForAdminAsync(Guid contentId, CancellationToken ct)
    {
        var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == contentId, ct).ConfigureAwait(false);
        if (node is null || node.Status == ContentStatus.Trashed)
        {
            return Result<LoadedContent>.Failure(WikiErrors.ContentNotFound);
        }

        var space = await db.Spaces.AsNoTracking().FirstAsync(s => s.Id == node.SpaceId, ct).ConfigureAwait(false);
        var spaceRights = await authz.GetSpaceRightsAsync(space, ct).ConfigureAwait(false);
        var provider = providers.Get(node.ContentType);
        var rights = await authz.GetContentRightsAsync(node, spaceRights, provider, ct).ConfigureAwait(false);
        if (!rights.CanView)
        {
            if (!spaceRights.CanAdminister)
            {
                return Result<LoadedContent>.Failure(WikiErrors.ContentNotFound);
            }

            rights = rights with { CanRestrict = true };
        }

        if (!rights.CanRestrict)
        {
            return Result<LoadedContent>.Failure(WikiErrors.Forbidden);
        }

        return Result<LoadedContent>.Success(new LoadedContent(node, spaceRights, provider, rights));
    }
}