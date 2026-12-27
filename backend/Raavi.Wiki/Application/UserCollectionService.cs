using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Features;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record UserCollectionSummaryDto(
    Guid Id,
    string Name,
    int ItemCount,
    DateTimeOffset UpdatedAt,
    bool SharedWithMe = false,
    string? OwnerDisplayName = null);

public sealed record UserCollectionItemDto(
    Guid Id,
    string Kind,
    Guid TargetId,
    string Title,
    string SpaceKey,
    int SortOrder);

public sealed record UserCollectionDetailDto(
    Guid Id,
    string Name,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<UserCollectionItemDto> Items,
    bool CanEdit,
    string? OwnerDisplayName = null);

public sealed record CollectionShareDto(string SubjectType, Guid SubjectId, string DisplayName);

public sealed record CreateUserCollectionRequest(string Name);

public sealed record RenameUserCollectionRequest(string Name);

public sealed record AddCollectionItemRequest(string Kind, Guid TargetId);

public sealed record SetCollectionSharesRequest(IReadOnlyList<Guid>? UserIds, IReadOnlyList<Guid>? GroupIds);

/// <summary>Named favorites collections (P1.05).</summary>
public sealed class UserCollectionService(
    WikiDbContext db,
    WikiAuthorizer authz,
    ICurrentUser current,
    IClock clock,
    IRaaviFeatureGate features,
    IPrincipalDirectory directory)
{
    public const int MaxCollections = 12;
    public const int MaxItemsPerCollection = 64;
    public const int MaxSharesPerCollection = 24;

    public static readonly HashSet<string> KnownKinds = new(StringComparer.OrdinalIgnoreCase) { "page", "whiteboard" };

    public async Task<IReadOnlyList<UserCollectionSummaryDto>> ListMineAsync(CancellationToken ct)
    {
        var me = current.UserId;
        var owned = await db.UserNamedLists.AsNoTracking().Where(c => c.UserId == me).OrderBy(c => c.Name).ToListAsync(ct).ConfigureAwait(false);
        var principal = await directory.GetPrincipalAsync(me, fresh: false, ct).ConfigureAwait(false);
        var groupIds = principal.GroupIds;
        var sharedColIds = await db.UserNamedListShares.AsNoTracking()
            .Where(s => s.GranteeUserId == me)
            .Select(s => s.CollectionId)
            .ToListAsync(ct).ConfigureAwait(false);
        if (groupIds.Count > 0)
        {
            var viaGroup = await db.UserNamedListGroupShares.AsNoTracking()
                .Where(s => groupIds.Contains(s.GranteeGroupId))
                .Select(s => s.CollectionId)
                .ToListAsync(ct).ConfigureAwait(false);
            sharedColIds = sharedColIds.Concat(viaGroup).Distinct().ToList();
        }
        var shared = sharedColIds.Count == 0
            ? []
            : await db.UserNamedLists.AsNoTracking().Where(c => sharedColIds.Contains(c.Id)).OrderBy(c => c.Name).ToListAsync(ct).ConfigureAwait(false);

        var cols = owned.Concat(shared.Where(s => owned.All(o => o.Id != s.Id))).ToList();
        if (cols.Count == 0)
        {
            return [];
        }

        var ids = cols.Select(c => c.Id).ToList();
        var counts = await db.UserNamedListItems.AsNoTracking()
            .Where(i => ids.Contains(i.CollectionId))
            .GroupBy(i => i.CollectionId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct).ConfigureAwait(false);

        var ownerIds = shared.Select(c => c.UserId).Distinct().ToList();
        var ownerNames = ownerIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await directory.GetUserNamesAsync(ownerIds, ct).ConfigureAwait(false);

        return cols.Select(c =>
        {
            var sharedWithMe = c.UserId != me;
            string? ownerDisplay = sharedWithMe && ownerNames.TryGetValue(c.UserId, out var n) ? n : null;
            return new UserCollectionSummaryDto(c.Id, c.Name, counts.GetValueOrDefault(c.Id), c.UpdatedAt, sharedWithMe, ownerDisplay);
        }).ToList();
    }

    public async Task<Result<UserCollectionDetailDto>> GetAsync(Guid id, CancellationToken ct)
    {
        var loaded = await LoadReadableAsync(id, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<UserCollectionDetailDto>.Failure(loaded.Error!);
        }

        var (col, canEdit) = loaded.Value;
        var items = await LoadItemDtosAsync(col.Id, ct).ConfigureAwait(false);
        string? ownerName = null;
        if (!canEdit)
        {
            var names = await directory.GetUserNamesAsync([col.UserId], ct).ConfigureAwait(false);
            ownerName = names.GetValueOrDefault(col.UserId);
        }

        return Result<UserCollectionDetailDto>.Success(new UserCollectionDetailDto(col.Id, col.Name, col.UpdatedAt, items, canEdit, ownerName));
    }

    public async Task<Result<IReadOnlyList<CollectionShareDto>>> ListSharesAsync(Guid id, CancellationToken ct)
    {
        var loaded = await LoadOwnedAsync(id, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<CollectionShareDto>>.Failure(loaded.Error!);
        }

        var userRows = await db.UserNamedListShares.AsNoTracking()
            .Where(s => s.CollectionId == id)
            .OrderBy(s => s.CreatedAt)
            .ToListAsync(ct).ConfigureAwait(false);
        var groupRows = await db.UserNamedListGroupShares.AsNoTracking()
            .Where(s => s.CollectionId == id)
            .OrderBy(s => s.CreatedAt)
            .ToListAsync(ct).ConfigureAwait(false);
        if (userRows.Count == 0 && groupRows.Count == 0)
        {
            return Result<IReadOnlyList<CollectionShareDto>>.Success([]);
        }

        var userIds = userRows.Select(r => r.GranteeUserId).ToList();
        var userNames = userIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await directory.GetUserNamesAsync(userIds, ct).ConfigureAwait(false);
        var gIds = groupRows.Select(r => r.GranteeGroupId).ToList();
        var groupNames = gIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await directory.GetGroupNamesAsync(gIds, ct).ConfigureAwait(false);

        var dtos = new List<CollectionShareDto>(userRows.Count + groupRows.Count);
        foreach (var r in userRows)
        {
            if (userNames.TryGetValue(r.GranteeUserId, out var name))
            {
                dtos.Add(new CollectionShareDto("user", r.GranteeUserId, name));
            }
        }

        foreach (var r in groupRows)
        {
            if (groupNames.TryGetValue(r.GranteeGroupId, out var name))
            {
                dtos.Add(new CollectionShareDto("group", r.GranteeGroupId, name));
            }
        }

        return Result<IReadOnlyList<CollectionShareDto>>.Success(dtos);
    }

    public async Task<Result<IReadOnlyList<CollectionShareDto>>> SetSharesAsync(Guid id, SetCollectionSharesRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var loaded = await LoadOwnedAsync(id, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<CollectionShareDto>>.Failure(loaded.Error!);
        }

        var me = current.UserId;
        var distinctUsers = (request.UserIds ?? Array.Empty<Guid>()).Where(u => u != me).Distinct().ToList();
        var distinctGroups = (request.GroupIds ?? Array.Empty<Guid>()).Distinct().ToList();
        if (distinctUsers.Count + distinctGroups.Count > MaxSharesPerCollection)
        {
            return Result<IReadOnlyList<CollectionShareDto>>.Failure(
                new Error("collection.shares_limit", "Too many people on the share list.", ErrorKind.Conflict));
        }

        foreach (var userId in distinctUsers)
        {
            var principal = await directory.GetPrincipalAsync(userId, fresh: true, ct).ConfigureAwait(false);
            if (!principal.IsActiveMember)
            {
                return Result<IReadOnlyList<CollectionShareDto>>.Failure(
                    new Error("collection.share_member_invalid", "Every shared user must be an active workspace member.", ErrorKind.Validation));
            }
        }

        if (distinctGroups.Count > 0)
        {
            var groupNames = await directory.GetGroupNamesAsync(distinctGroups, ct).ConfigureAwait(false);
            if (groupNames.Count != distinctGroups.Count)
            {
                return Result<IReadOnlyList<CollectionShareDto>>.Failure(
                    new Error("collection.share_group_invalid", "Every shared group must exist in this workspace.", ErrorKind.Validation));
            }
        }

        var existingUsers = await db.UserNamedListShares.Where(s => s.CollectionId == id).ToListAsync(ct).ConfigureAwait(false);
        var existingGroups = await db.UserNamedListGroupShares.Where(s => s.CollectionId == id).ToListAsync(ct).ConfigureAwait(false);
        db.UserNamedListShares.RemoveRange(existingUsers);
        db.UserNamedListGroupShares.RemoveRange(existingGroups);
        var now = clock.UtcNow;
        foreach (var userId in distinctUsers)
        {
            db.UserNamedListShares.Add(UserNamedListShare.Create(id, userId, now));
        }

        foreach (var groupId in distinctGroups)
        {
            db.UserNamedListGroupShares.Add(UserNamedListGroupShare.Create(id, groupId, now));
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return await ListSharesAsync(id, ct).ConfigureAwait(false);
    }

    public async Task<Result<UserCollectionSummaryDto>> CreateAsync(CreateUserCollectionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = TrimName(request.Name);
        if (name.Length == 0)
        {
            return Result<UserCollectionSummaryDto>.Failure(new Error("collection.name_required", "Name is required.", ErrorKind.Validation));
        }

        var me = current.UserId;
        var count = await db.UserNamedLists.CountAsync(c => c.UserId == me, ct).ConfigureAwait(false);
        if (count >= MaxCollections)
        {
            return Result<UserCollectionSummaryDto>.Failure(new Error("collection.limit", "Collection limit reached.", ErrorKind.Conflict));
        }

        var now = clock.UtcNow;
        var col = UserNamedList.Create(me, name, now);
        db.UserNamedLists.Add(col);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<UserCollectionSummaryDto>.Success(new UserCollectionSummaryDto(col.Id, col.Name, 0, col.UpdatedAt));
    }

    public async Task<Result<UserCollectionSummaryDto>> RenameAsync(Guid id, RenameUserCollectionRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var loaded = await LoadOwnedAsync(id, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<UserCollectionSummaryDto>.Failure(loaded.Error!);
        }

        var name = TrimName(request.Name);
        if (name.Length == 0)
        {
            return Result<UserCollectionSummaryDto>.Failure(new Error("collection.name_required", "Name is required.", ErrorKind.Validation));
        }

        var now = clock.UtcNow;
        loaded.Value.Rename(name, now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        var itemCount = await db.UserNamedListItems.CountAsync(i => i.CollectionId == id, ct).ConfigureAwait(false);
        return Result<UserCollectionSummaryDto>.Success(new UserCollectionSummaryDto(loaded.Value.Id, loaded.Value.Name, itemCount, loaded.Value.UpdatedAt));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        var loaded = await LoadOwnedAsync(id, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result.Failure(loaded.Error!);
        }

        var items = await db.UserNamedListItems.Where(i => i.CollectionId == id).ToListAsync(ct).ConfigureAwait(false);
        var shares = await db.UserNamedListShares.Where(s => s.CollectionId == id).ToListAsync(ct).ConfigureAwait(false);
        var groupShares = await db.UserNamedListGroupShares.Where(s => s.CollectionId == id).ToListAsync(ct).ConfigureAwait(false);
        db.UserNamedListItems.RemoveRange(items);
        db.UserNamedListShares.RemoveRange(shares);
        db.UserNamedListGroupShares.RemoveRange(groupShares);
        db.UserNamedLists.Remove(loaded.Value);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<UserCollectionItemDto>> AddItemAsync(Guid id, AddCollectionItemRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var kind = NormalizeKind(request.Kind);
        if (kind is null)
        {
            return Result<UserCollectionItemDto>.Failure(new Error("collection.kind_invalid", "Item kind is invalid.", ErrorKind.Validation));
        }

        if (kind == "whiteboard" && !await features.IsEnabledAsync(RaaviFeatures.Whiteboards, ct).ConfigureAwait(false))
        {
            return Result<UserCollectionItemDto>.Failure(WikiErrors.Forbidden);
        }

        var loaded = await LoadOwnedAsync(id, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<UserCollectionItemDto>.Failure(loaded.Error!);
        }

        var resolved = await ResolveTargetAsync(kind, request.TargetId, ct).ConfigureAwait(false);
        if (!resolved.IsSuccess)
        {
            return Result<UserCollectionItemDto>.Failure(resolved.Error!);
        }

        var existing = await db.UserNamedListItems.FirstOrDefaultAsync(
            i => i.CollectionId == id && i.ItemKind == kind && i.TargetId == request.TargetId,
            ct).ConfigureAwait(false);
        if (existing is not null)
        {
            return Result<UserCollectionItemDto>.Success(new UserCollectionItemDto(existing.Id, kind, request.TargetId, resolved.Value.Title, resolved.Value.SpaceKey, existing.SortOrder));
        }

        var itemCount = await db.UserNamedListItems.CountAsync(i => i.CollectionId == id, ct).ConfigureAwait(false);
        if (itemCount >= MaxItemsPerCollection)
        {
            return Result<UserCollectionItemDto>.Failure(new Error("collection.items_limit", "Collection item limit reached.", ErrorKind.Conflict));
        }

        var now = clock.UtcNow;
        var item = UserNamedListItem.Create(id, kind, request.TargetId, itemCount, now);
        db.UserNamedListItems.Add(item);
        loaded.Value.Rename(loaded.Value.Name, now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<UserCollectionItemDto>.Success(new UserCollectionItemDto(item.Id, kind, request.TargetId, resolved.Value.Title, resolved.Value.SpaceKey, item.SortOrder));
    }

    public async Task<Result> RemoveItemAsync(Guid collectionId, Guid itemId, CancellationToken ct)
    {
        var loaded = await LoadOwnedAsync(collectionId, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result.Failure(loaded.Error!);
        }

        var item = await db.UserNamedListItems.FirstOrDefaultAsync(i => i.Id == itemId && i.CollectionId == collectionId, ct).ConfigureAwait(false);
        if (item is null)
        {
            return Result.Success();
        }

        db.UserNamedListItems.Remove(item);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    private async Task<Result<UserNamedList>> LoadOwnedAsync(Guid id, bool track, CancellationToken ct)
    {
        var me = current.UserId;
        var q = track ? db.UserNamedLists : db.UserNamedLists.AsNoTracking();
        var col = await q.FirstOrDefaultAsync(c => c.Id == id && c.UserId == me, ct).ConfigureAwait(false);
        return col is null
            ? Result<UserNamedList>.Failure(new Error("collection.not_found", "Collection not found.", ErrorKind.NotFound))
            : Result<UserNamedList>.Success(col);
    }

    private async Task<Result<(UserNamedList Col, bool CanEdit)>> LoadReadableAsync(Guid id, CancellationToken ct)
    {
        var me = current.UserId;
        var col = await db.UserNamedLists.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct).ConfigureAwait(false);
        if (col is null)
        {
            return Result<(UserNamedList, bool)>.Failure(new Error("collection.not_found", "Collection not found.", ErrorKind.NotFound));
        }

        if (col.UserId == me)
        {
            return Result<(UserNamedList, bool)>.Success((col, true));
        }

        if (await db.UserNamedListShares.AsNoTracking().AnyAsync(s => s.CollectionId == id && s.GranteeUserId == me, ct).ConfigureAwait(false))
        {
            return Result<(UserNamedList, bool)>.Success((col, false));
        }

        var principal = await directory.GetPrincipalAsync(me, fresh: false, ct).ConfigureAwait(false);
        if (principal.GroupIds.Count > 0)
        {
            var viaGroup = await db.UserNamedListGroupShares.AsNoTracking()
                .AnyAsync(s => s.CollectionId == id && principal.GroupIds.Contains(s.GranteeGroupId), ct).ConfigureAwait(false);
            if (viaGroup)
            {
                return Result<(UserNamedList, bool)>.Success((col, false));
            }
        }

        return Result<(UserNamedList, bool)>.Failure(new Error("collection.not_found", "Collection not found.", ErrorKind.NotFound));
    }

    private async Task<IReadOnlyList<UserCollectionItemDto>> LoadItemDtosAsync(Guid collectionId, CancellationToken ct)
    {
        var rows = await db.UserNamedListItems.AsNoTracking()
            .Where(i => i.CollectionId == collectionId)
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.AddedAt)
            .ToListAsync(ct).ConfigureAwait(false);

        var list = new List<UserCollectionItemDto>();
        foreach (var row in rows)
        {
            var kind = row.ItemKind;
            var resolved = await ResolveTargetAsync(kind, row.TargetId, ct).ConfigureAwait(false);
            if (!resolved.IsSuccess)
            {
                continue;
            }

            list.Add(new UserCollectionItemDto(row.Id, kind, row.TargetId, resolved.Value.Title, resolved.Value.SpaceKey, row.SortOrder));
        }

        return list;
    }

    private async Task<Result<(string Title, string SpaceKey)>> ResolveTargetAsync(string kind, Guid targetId, CancellationToken ct)
    {
        if (kind == "page")
        {
            var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(
                n => n.Id == targetId && n.Status == ContentStatus.Current && n.ContentType == PageContentProvider.Type,
                ct).ConfigureAwait(false);
            if (node is null)
            {
                return Result<(string, string)>.Failure(WikiErrors.ContentNotFound);
            }

            var viewable = await authz.FilterViewableAsync([(node.Id, node.SpaceId)], ct).ConfigureAwait(false);
            if (!viewable.Contains(node.Id))
            {
                return Result<(string, string)>.Failure(WikiErrors.ContentNotFound);
            }

            var space = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Id == node.SpaceId, ct).ConfigureAwait(false);
            return space is null
                ? Result<(string, string)>.Failure(WikiErrors.ContentNotFound)
                : Result<(string, string)>.Success((node.Title, space.Key));
        }

        var board = await db.Whiteboards.AsNoTracking().FirstOrDefaultAsync(b => b.Id == targetId, ct).ConfigureAwait(false);
        if (board is null)
        {
            return Result<(string, string)>.Failure(WhiteboardService.NotFound);
        }

        var spaceRow = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Id == board.SpaceId, ct).ConfigureAwait(false);
        if (spaceRow is null)
        {
            return Result<(string, string)>.Failure(WhiteboardService.NotFound);
        }

        var rights = await authz.GetSpaceRightsAsync(spaceRow, ct).ConfigureAwait(false);
        return rights.CanView
            ? Result<(string, string)>.Success((board.Title, spaceRow.Key))
            : Result<(string, string)>.Failure(WhiteboardService.NotFound);
    }

    private static string? NormalizeKind(string? kind) =>
        KnownKinds.Contains(kind ?? "") ? kind!.ToLowerInvariant() : null;

    private static string TrimName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "";
        }

        var t = name.Trim();
        return t.Length <= UserNamedList.MaxNameLength ? t : t[..UserNamedList.MaxNameLength];
    }
}