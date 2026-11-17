using Microsoft.EntityFrameworkCore;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record ShortcutDto(Guid Id, string Label, string Href, string? Icon, int Order);
public sealed record UpsertShortcutItem(string Label, string Href, string? Icon);

/// <summary>Space sidebar shortcuts: ordered list of quick links managed by space administrators.</summary>
public sealed class SpaceShortcutService(WikiDbContext db, SpaceService spaces)
{
    public async Task<Result<IReadOnlyList<ShortcutDto>>> GetAsync(string spaceKey, CancellationToken ct)
    {
        var loaded = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (loaded is null)
        {
            return Result<IReadOnlyList<ShortcutDto>>.Failure(WikiErrors.SpaceNotFound);
        }

        var rows = await db.SpaceShortcuts.AsNoTracking()
            .Where(s => s.SpaceId == loaded.Space.Id)
            .OrderBy(s => s.Order)
            .Select(s => new ShortcutDto(s.Id, s.Label, s.Href, s.Icon, s.Order))
            .ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<ShortcutDto>>.Success(rows);
    }

    public async Task<Result<IReadOnlyList<ShortcutDto>>> ReplaceAsync(string spaceKey, IReadOnlyList<UpsertShortcutItem> items, CancellationToken ct)
    {
        var loaded = await spaces.LoadAsync(spaceKey, requireView: false, ct).ConfigureAwait(false);
        if (loaded is null)
        {
            return Result<IReadOnlyList<ShortcutDto>>.Failure(WikiErrors.SpaceNotFound);
        }

        if (!loaded.CanAdminister)
        {
            return Result<IReadOnlyList<ShortcutDto>>.Failure(WikiErrors.Forbidden);
        }

        var spaceId = loaded.Space.Id;
        var tenantId = loaded.Space.TenantId;

        var existing = await db.SpaceShortcuts.Where(s => s.SpaceId == spaceId).ToListAsync(ct).ConfigureAwait(false);
        db.SpaceShortcuts.RemoveRange(existing);

        var result = new List<ShortcutDto>();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var sc = SpaceShortcut.Create(tenantId, spaceId, i + 1, item.Label, item.Href, item.Icon);
            db.SpaceShortcuts.Add(sc);
            result.Add(new ShortcutDto(sc.Id, sc.Label, sc.Href, sc.Icon, sc.Order));
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<ShortcutDto>>.Success(result);
    }
}
