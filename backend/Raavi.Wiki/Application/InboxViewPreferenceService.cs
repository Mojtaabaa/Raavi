using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record InboxViewPreferenceDto(string Filter, bool ShowArchived);

public sealed record PutInboxViewPreferenceRequest(string? Filter, bool? ShowArchived);

/// <summary>Server-backed inbox filter + archived toggle (P1.02).</summary>
public sealed class InboxViewPreferenceService(WikiDbContext db, ICurrentUser current, IClock clock)
{
    public static readonly HashSet<string> KnownFilters = new(StringComparer.OrdinalIgnoreCase)
    {
        "all", "notifications", "approvals", "agents", "tasks", "captures",
    };

    public async Task<InboxViewPreferenceDto> GetMineAsync(CancellationToken ct)
    {
        var row = await db.InboxViewPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == current.UserId, ct).ConfigureAwait(false);
        return row is null ? new InboxViewPreferenceDto("all", false) : new InboxViewPreferenceDto(NormalizeFilter(row.Filter), row.ShowArchived);
    }

    public async Task<Result<InboxViewPreferenceDto>> PutAsync(PutInboxViewPreferenceRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var filter = NormalizeFilter(request.Filter ?? "all");
        var showArchived = request.ShowArchived ?? false;
        var me = current.UserId;
        var now = clock.UtcNow;
        var row = await db.InboxViewPreferences.FirstOrDefaultAsync(p => p.UserId == me, ct).ConfigureAwait(false);
        if (row is null)
        {
            row = InboxViewPreference.Create(me, now);
            row.Update(filter, showArchived, now);
            db.InboxViewPreferences.Add(row);
        }
        else
        {
            row.Update(filter, showArchived, now);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<InboxViewPreferenceDto>.Success(new InboxViewPreferenceDto(filter, showArchived));
    }

    private static string NormalizeFilter(string? filter) =>
        KnownFilters.Contains(filter ?? "") ? filter!.ToLowerInvariant() : "all";
}