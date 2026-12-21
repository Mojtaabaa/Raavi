using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;
using Raavi.Application.Abstractions.Authorization;

namespace Raavi.Wiki.Application;

public sealed class PageHighlightService(
    WikiDbContext db,
    WikiAuthorizer authz,
    IPublicReadAuthorizer publicAuthorizer,
    ICurrentUser current,
    IClock clock)
{
    public const int MaxHighlightsPerPage = 200;
    public const int MaxExactLength = 500;
    public const int MaxContextLength = 64;
    private static readonly HashSet<string> AllowedColors = new(StringComparer.OrdinalIgnoreCase) { "amber", "mint", "sky", "rose" };

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<Result<PageHighlightsDto>> GetForMemberAsync(Guid contentId, CancellationToken ct)
    {
        var node = await LoadNodeAsync(contentId, ct).ConfigureAwait(false);
        if (node is null)
        {
            return Result<PageHighlightsDto>.Failure(WikiErrors.ContentNotFound);
        }

        if (!await CanMemberViewAsync(node, ct).ConfigureAwait(false))
        {
            return Result<PageHighlightsDto>.Failure(WikiErrors.ContentNotFound);
        }

        var row = await db.ContentPagePersonalHighlights.AsNoTracking()
            .FirstOrDefaultAsync(h => h.UserId == current.UserId && h.ContentId == contentId, ct).ConfigureAwait(false);
        return Result<PageHighlightsDto>.Success(ToDto(row?.Json, node.CurrentVersionId));
    }

    public async Task<Result<PageHighlightsDto>> ReplaceForMemberAsync(Guid contentId, PutPageHighlightsRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var node = await LoadNodeAsync(contentId, ct).ConfigureAwait(false);
        if (node is null)
        {
            return Result<PageHighlightsDto>.Failure(WikiErrors.ContentNotFound);
        }

        if (!await CanMemberViewAsync(node, ct).ConfigureAwait(false))
        {
            return Result<PageHighlightsDto>.Failure(WikiErrors.ContentNotFound);
        }

        var normalized = NormalizeItems(body.Items, node.CurrentVersionId);
        if (!normalized.IsSuccess)
        {
            return Result<PageHighlightsDto>.Failure(normalized.Error!);
        }

        var json = JsonSerializer.Serialize(normalized.Value, JsonOptions);
        if (json.Length > ContentPagePersonalHighlights.MaxJsonLength)
        {
            return Result<PageHighlightsDto>.Failure(new Error("highlights.too_large", "Too many highlights on this page.", ErrorKind.Validation));
        }

        var me = current.UserId;
        var row = await db.ContentPagePersonalHighlights.FirstOrDefaultAsync(h => h.UserId == me && h.ContentId == contentId, ct).ConfigureAwait(false);
        var now = clock.UtcNow;
        if (row is null)
        {
            row = ContentPagePersonalHighlights.CreateForUser(me, contentId, now);
            db.ContentPagePersonalHighlights.Add(row);
        }

        row.ReplaceJson(json, now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<PageHighlightsDto>.Success(ToDto(json, node.CurrentVersionId));
    }

    public async Task<Result<PageHighlightsDto>> GetForPublicGuestAsync(string spaceKey, string slug, Guid guestId, CancellationToken ct)
    {
        var node = await ResolvePublicReadableNodeAsync(spaceKey, slug, ct).ConfigureAwait(false);
        if (node is null)
        {
            return Result<PageHighlightsDto>.Failure(PublicDocumentationErrors.NotFound);
        }

        var row = await db.ContentPagePersonalHighlights.AsNoTracking()
            .FirstOrDefaultAsync(h => h.GuestId == guestId && h.ContentId == node.Id, ct).ConfigureAwait(false);
        return Result<PageHighlightsDto>.Success(ToDto(row?.Json, node.CurrentVersionId));
    }

    public async Task<Result<PageHighlightsDto>> ReplaceForPublicGuestAsync(string spaceKey, string slug, Guid guestId, PutPageHighlightsRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var node = await ResolvePublicReadableNodeAsync(spaceKey, slug, ct).ConfigureAwait(false);
        if (node is null)
        {
            return Result<PageHighlightsDto>.Failure(PublicDocumentationErrors.NotFound);
        }

        var normalized = NormalizeItems(body.Items, node.CurrentVersionId);
        if (!normalized.IsSuccess)
        {
            return Result<PageHighlightsDto>.Failure(normalized.Error!);
        }

        var json = JsonSerializer.Serialize(normalized.Value, JsonOptions);
        if (json.Length > ContentPagePersonalHighlights.MaxJsonLength)
        {
            return Result<PageHighlightsDto>.Failure(new Error("highlights.too_large", "Too many highlights on this page.", ErrorKind.Validation));
        }

        var row = await db.ContentPagePersonalHighlights.FirstOrDefaultAsync(h => h.GuestId == guestId && h.ContentId == node.Id, ct).ConfigureAwait(false);
        var now = clock.UtcNow;
        if (row is null)
        {
            row = ContentPagePersonalHighlights.CreateForGuest(guestId, node.Id, now);
            db.ContentPagePersonalHighlights.Add(row);
        }

        row.ReplaceJson(json, now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<PageHighlightsDto>.Success(ToDto(json, node.CurrentVersionId));
    }

    public async Task<Result<MergeGuestHighlightsResultDto>> MergeGuestAsync(Guid guestId, CancellationToken ct)
    {
        var guestRows = await db.ContentPagePersonalHighlights.Where(h => h.GuestId == guestId).ToListAsync(ct).ConfigureAwait(false);
        if (guestRows.Count == 0)
        {
            return Result<MergeGuestHighlightsResultDto>.Success(new MergeGuestHighlightsResultDto(0, 0));
        }

        var contentIds = guestRows.Select(r => r.ContentId).Distinct().ToList();
        var nodes = await db.Nodes.AsNoTracking()
            .Where(n => contentIds.Contains(n.Id) && n.ContentType == PageContentProvider.Type)
            .Select(n => new { n.Id, n.SpaceId })
            .ToListAsync(ct).ConfigureAwait(false);
        var viewable = await authz.FilterViewableAsync(nodes.Select(n => (n.Id, n.SpaceId)).ToList(), ct).ConfigureAwait(false);
        var me = current.UserId;
        var now = clock.UtcNow;
        var pagesMerged = 0;
        var highlightsAdded = 0;
        foreach (var guestRow in guestRows)
        {
            if (!viewable.Contains(guestRow.ContentId))
            {
                continue;
            }

            var guestItems = DeserializeItems(guestRow.Json);
            var userRow = await db.ContentPagePersonalHighlights
                .FirstOrDefaultAsync(h => h.UserId == me && h.ContentId == guestRow.ContentId, ct).ConfigureAwait(false);
            var mergedMap = DeserializeItems(userRow?.Json ?? "[]").ToDictionary(i => i.Id);
            var addedHere = 0;
            foreach (var item in guestItems)
            {
                if (mergedMap.ContainsKey(item.Id))
                {
                    continue;
                }

                if (mergedMap.Count >= MaxHighlightsPerPage)
                {
                    break;
                }

                mergedMap[item.Id] = item;
                addedHere++;
            }

            if (userRow is null && mergedMap.Count == 0)
            {
                db.ContentPagePersonalHighlights.Remove(guestRow);
                continue;
            }

            var json = JsonSerializer.Serialize(mergedMap.Values.Take(MaxHighlightsPerPage).ToList(), JsonOptions);
            if (userRow is null)
            {
                userRow = ContentPagePersonalHighlights.CreateForUser(me, guestRow.ContentId, now);
                db.ContentPagePersonalHighlights.Add(userRow);
            }

            userRow.ReplaceJson(json, now);
            db.ContentPagePersonalHighlights.Remove(guestRow);
            pagesMerged++;
            highlightsAdded += addedHere;
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<MergeGuestHighlightsResultDto>.Success(new MergeGuestHighlightsResultDto(pagesMerged, highlightsAdded));
    }

    private async Task<ContentNode?> LoadNodeAsync(Guid contentId, CancellationToken ct) =>
        await db.Nodes.AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == contentId && n.ContentType == PageContentProvider.Type, ct).ConfigureAwait(false);

    private async Task<bool> CanMemberViewAsync(ContentNode node, CancellationToken ct)
    {
        var viewable = await authz.FilterViewableAsync([(node.Id, node.SpaceId)], ct).ConfigureAwait(false);
        return viewable.Contains(node.Id);
    }

    private async Task<ContentNode?> ResolvePublicReadableNodeAsync(string spaceKey, string slug, CancellationToken ct)
    {
        var space = await db.Spaces.AsNoTracking().FirstOrDefaultAsync(s => s.Key == spaceKey, ct).ConfigureAwait(false);
        if (space is null)
        {
            return null;
        }

        var node = await db.Nodes.AsNoTracking()
            .FirstOrDefaultAsync(n => n.SpaceId == space.Id && n.Slug == slug && n.Status == ContentStatus.Current, ct).ConfigureAwait(false);
        if (node is null || node.CurrentVersionId is null)
        {
            return null;
        }

        return await publicAuthorizer.CanReadPageAsync(node.Id, ct).ConfigureAwait(false) ? node : null;
    }

    private static Result<IReadOnlyList<PageHighlightItemDto>> NormalizeItems(IReadOnlyList<PageHighlightItemDto> items, Guid? defaultVersionId)
    {
        if (items.Count > MaxHighlightsPerPage)
        {
            return Result<IReadOnlyList<PageHighlightItemDto>>.Failure(new Error("highlights.limit", "Highlight limit reached for this page.", ErrorKind.Validation));
        }

        var seen = new HashSet<Guid>();
        var list = new List<PageHighlightItemDto>(items.Count);
        foreach (var item in items)
        {
            if (item.Id == Guid.Empty || !seen.Add(item.Id))
            {
                return Result<IReadOnlyList<PageHighlightItemDto>>.Failure(new Error("highlights.invalid", "Invalid highlight id.", ErrorKind.Validation));
            }

            if (!AllowedColors.Contains(item.Color))
            {
                return Result<IReadOnlyList<PageHighlightItemDto>>.Failure(new Error("highlights.invalid_color", "Invalid highlight color.", ErrorKind.Validation));
            }

            var exact = item.Exact?.Trim() ?? string.Empty;
            if (exact.Length == 0 || exact.Length > MaxExactLength)
            {
                return Result<IReadOnlyList<PageHighlightItemDto>>.Failure(new Error("highlights.invalid_quote", "Highlight text is empty or too long.", ErrorKind.Validation));
            }

            var prefix = TrimContext(item.Prefix);
            var suffix = TrimContext(item.Suffix);
            var created = item.CreatedAt == default ? DateTimeOffset.UtcNow : item.CreatedAt;
            list.Add(new PageHighlightItemDto(item.Id, item.Color.ToLowerInvariant(), exact, prefix, suffix, item.SavedAtVersionId ?? defaultVersionId, created));
        }

        return Result<IReadOnlyList<PageHighlightItemDto>>.Success(list);
    }

    private static string TrimContext(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= MaxContextLength ? value : value[..MaxContextLength];
    }

    private static PageHighlightsDto ToDto(string? json, Guid? versionId) =>
        new(DeserializeItems(json), versionId);

    private static List<PageHighlightItemDto> DeserializeItems(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<PageHighlightItemDto>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}