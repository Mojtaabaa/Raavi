using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record TaskFilterPresetStateDto(string Filter, string SourceKind, bool ShowArchived, string Layout);

public sealed record TaskFilterPresetDto(Guid Id, string Name, string? SpaceKey, TaskFilterPresetStateDto State);

public sealed record PutTaskFilterPresetRequest(
    Guid? Id,
    string Name,
    string? SpaceKey,
    string? Filter,
    string? SourceKind,
    string? Layout,
    bool? ShowArchived);

public sealed record MergeTaskFilterPresetItemDto(
    Guid? Id,
    string Name,
    string? SpaceKey,
    string? Filter,
    string? SourceKind,
    string? Layout,
    bool? ShowArchived);

public sealed record MergeTaskFilterPresetsRequest(IReadOnlyList<MergeTaskFilterPresetItemDto>? Presets);

/// <summary>Server-backed task view filter presets (P3.01).</summary>
public sealed class TaskFilterPresetService(WikiDbContext db, ICurrentUser current, IClock clock)
{
    public const int MaxPresetsPerUser = 40;

    public async Task<IReadOnlyList<TaskFilterPresetDto>> ListMineAsync(CancellationToken ct)
    {
        var me = current.UserId;
        var rows = await db.UserTaskFilterPresets.AsNoTracking()
            .Where(p => p.UserId == me)
            .OrderBy(p => p.SpaceKey)
            .ThenBy(p => p.Name)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return rows.Select(ToDto).ToList();
    }

    public async Task<Result<TaskFilterPresetDto>> PutAsync(PutTaskFilterPresetRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var name = Trim(request.Name, UserTaskFilterPreset.MaxNameLength);
        if (name.Length == 0)
        {
            return Result<TaskFilterPresetDto>.Failure(new Error("taskFilterPreset.name", "Name is required.", ErrorKind.Validation));
        }

        var spaceKey = TrimNullable(request.SpaceKey, UserTaskFilterPreset.MaxSpaceKeyLength)?.ToUpperInvariant();
        var filter = NormalizeFilter(request.Filter);
        var sourceKind = NormalizeSourceKind(request.SourceKind);
        var layout = NormalizeLayout(request.Layout);
        var showArchived = request.ShowArchived ?? false;
        var now = clock.UtcNow;
        var me = current.UserId;
        var id = request.Id ?? Guid.NewGuid();

        var row = await db.UserTaskFilterPresets.FirstOrDefaultAsync(p => p.Id == id && p.UserId == me, ct).ConfigureAwait(false);
        if (row is null)
        {
            var count = await db.UserTaskFilterPresets.CountAsync(p => p.UserId == me, ct).ConfigureAwait(false);
            if (count >= MaxPresetsPerUser)
            {
                return Result<TaskFilterPresetDto>.Failure(
                    new Error("taskFilterPreset.limit", "Saved filter limit reached.", ErrorKind.Conflict));
            }

            var clash = await db.UserTaskFilterPresets.AnyAsync(
                p => p.UserId == me && p.SpaceKey == spaceKey && p.Name == name,
                ct).ConfigureAwait(false);
            if (clash)
            {
                return Result<TaskFilterPresetDto>.Failure(
                    new Error("taskFilterPreset.duplicate", "A filter with this name already exists for the space.", ErrorKind.Conflict));
            }

            row = UserTaskFilterPreset.Create(id, me, name, spaceKey, filter, sourceKind, layout, showArchived, now);
            db.UserTaskFilterPresets.Add(row);
        }
        else
        {
            var clash = await db.UserTaskFilterPresets.AnyAsync(
                p => p.UserId == me && p.Id != id && p.SpaceKey == spaceKey && p.Name == name,
                ct).ConfigureAwait(false);
            if (clash)
            {
                return Result<TaskFilterPresetDto>.Failure(
                    new Error("taskFilterPreset.duplicate", "A filter with this name already exists for the space.", ErrorKind.Conflict));
            }

            row.Update(name, spaceKey, filter, sourceKind, layout, showArchived, now);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<TaskFilterPresetDto>.Success(ToDto(row));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        var me = current.UserId;
        var row = await db.UserTaskFilterPresets.FirstOrDefaultAsync(p => p.Id == id && p.UserId == me, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result.Success();
        }

        db.UserTaskFilterPresets.Remove(row);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<int>> MergeFromClientAsync(MergeTaskFilterPresetsRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Presets is not { Count: > 0 })
        {
            return Result<int>.Success(0);
        }

        var me = current.UserId;
        var existing = await db.UserTaskFilterPresets.Where(p => p.UserId == me).ToListAsync(ct).ConfigureAwait(false);
        var byId = existing.ToDictionary(p => p.Id);
        var merged = 0;
        var now = clock.UtcNow;

        foreach (var item in request.Presets.Take(MaxPresetsPerUser))
        {
            var name = Trim(item.Name, UserTaskFilterPreset.MaxNameLength);
            if (name.Length == 0)
            {
                continue;
            }

            var spaceKey = TrimNullable(item.SpaceKey, UserTaskFilterPreset.MaxSpaceKeyLength)?.ToUpperInvariant();
            var filter = NormalizeFilter(item.Filter);
            var sourceKind = NormalizeSourceKind(item.SourceKind);
            var layout = NormalizeLayout(item.Layout);
            var showArchived = item.ShowArchived ?? false;

            UserTaskFilterPreset? row = null;
            if (item.Id is Guid id && byId.TryGetValue(id, out var found))
            {
                row = found;
            }
            else
            {
                row = existing.FirstOrDefault(p => p.SpaceKey == spaceKey && p.Name == name);
            }

            if (row is null)
            {
                if (existing.Count + merged >= MaxPresetsPerUser)
                {
                    break;
                }

                var newId = item.Id ?? Guid.NewGuid();
                if (byId.ContainsKey(newId))
                {
                    newId = Guid.NewGuid();
                }

                row = UserTaskFilterPreset.Create(newId, me, name, spaceKey, filter, sourceKind, layout, showArchived, now);
                db.UserTaskFilterPresets.Add(row);
                existing.Add(row);
                byId[newId] = row;
                merged++;
                continue;
            }

            row.Update(name, spaceKey, filter, sourceKind, layout, showArchived, now);
            merged++;
        }

        if (merged > 0)
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        return Result<int>.Success(merged);
    }

    private static TaskFilterPresetDto ToDto(UserTaskFilterPreset row) =>
        new(row.Id, row.Name, row.SpaceKey, new TaskFilterPresetStateDto(row.StatusFilter, row.SourceKind, row.ShowArchived, row.Layout));

    private static string NormalizeFilter(string? filter) =>
        filter switch
        {
            "Done" or "All" => filter,
            _ => "Open",
        };

    private static string NormalizeSourceKind(string? kind) =>
        kind switch
        {
            "Jira" or "All" => kind,
            _ => "Native",
        };

    private static string NormalizeLayout(string? layout) =>
        layout switch
        {
            "board" or "timeline" or "workload" or "analytics" => layout,
            _ => "list",
        };

    private static string Trim(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim()[..Math.Min(value.Trim().Length, max)];

    private static string? TrimNullable(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var t = value.Trim();
        return t.Length <= max ? t : t[..max];
    }
}