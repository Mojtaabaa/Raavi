using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record QuickCaptureDto(Guid Id, string Kind, string Title, string Body, string? SpaceKey, DateTimeOffset CreatedAt);

public sealed record AddQuickCaptureRequest(string Kind, string Title, string Body, string? SpaceKey);

public sealed record MergeQuickCaptureItemDto(Guid? Id, string Kind, string Title, string Body, string? SpaceKey, DateTimeOffset? CreatedAt);

public sealed record MergeQuickCapturesRequest(IReadOnlyList<MergeQuickCaptureItemDto>? Captures);

public sealed record AddQuickCaptureResultDto(QuickCaptureDto Item, bool Merged);

/// <summary>Server-backed personal capture queue (P2.06).</summary>
public sealed class QuickCaptureService(WikiDbContext db, ICurrentUser current, IClock clock)
{
    public const int MaxCapturesPerUser = 80;

    public async Task<IReadOnlyList<QuickCaptureDto>> ListMineAsync(CancellationToken ct)
    {
        var me = current.UserId;
        var rows = await db.UserQuickCaptures.AsNoTracking()
            .Where(c => c.UserId == me)
            .OrderByDescending(c => c.CreatedAt)
            .Take(MaxCapturesPerUser)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return rows.Select(ToDto).ToList();
    }

    public async Task<Result<AddQuickCaptureResultDto>> AddAsync(AddQuickCaptureRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var kind = QuickCaptureSupport.NormalizeKind(request.Kind);
        var title = Trim(request.Title, UserQuickCapture.MaxTitleLength);
        var body = Trim(request.Body, UserQuickCapture.MaxBodyLength);
        var spaceKey = TrimNullable(request.SpaceKey, UserQuickCapture.MaxSpaceKeyLength);
        var now = clock.UtcNow;
        var me = current.UserId;
        var normUrl = QuickCaptureSupport.IsUrlKind(kind) ? QuickCaptureSupport.NormalizeCaptureUrl(body) : null;

        if (normUrl is not null)
        {
            var existing = await db.UserQuickCaptures.FirstOrDefaultAsync(
                c => c.UserId == me && c.NormalizedUrl == normUrl,
                ct).ConfigureAwait(false);
            if (existing is not null)
            {
                existing.Update(kind, title.Length > 0 ? title : existing.Title, body, spaceKey ?? existing.SpaceKey, normUrl, now);
                await db.SaveChangesAsync(ct).ConfigureAwait(false);
                return Result<AddQuickCaptureResultDto>.Success(new AddQuickCaptureResultDto(ToDto(existing), true));
            }
        }

        var count = await db.UserQuickCaptures.CountAsync(c => c.UserId == me, ct).ConfigureAwait(false);
        if (count >= MaxCapturesPerUser)
        {
            return Result<AddQuickCaptureResultDto>.Failure(
                new Error("capture.limit", "Capture queue limit reached.", ErrorKind.Conflict));
        }

        var row = UserQuickCapture.Create(Guid.NewGuid(), me, kind, title, body, spaceKey, normUrl, now);
        db.UserQuickCaptures.Add(row);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<AddQuickCaptureResultDto>.Success(new AddQuickCaptureResultDto(ToDto(row), false));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        var me = current.UserId;
        var row = await db.UserQuickCaptures.FirstOrDefaultAsync(c => c.Id == id && c.UserId == me, ct).ConfigureAwait(false);
        if (row is null)
        {
            return Result.Success();
        }

        db.UserQuickCaptures.Remove(row);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result.Success();
    }

    public async Task<Result<int>> MergeFromClientAsync(MergeQuickCapturesRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Captures is not { Count: > 0 })
        {
            return Result<int>.Success(0);
        }

        var me = current.UserId;
        var existing = await db.UserQuickCaptures.Where(c => c.UserId == me).ToListAsync(ct).ConfigureAwait(false);
        var byId = existing.ToDictionary(c => c.Id);
        var byUrl = existing.Where(c => c.NormalizedUrl is not null).ToDictionary(c => c.NormalizedUrl!);
        var added = 0;
        var updated = false;

        foreach (var item in request.Captures.Take(MaxCapturesPerUser))
        {
            var kind = QuickCaptureSupport.NormalizeKind(item.Kind);
            var title = Trim(item.Title, UserQuickCapture.MaxTitleLength);
            var body = Trim(item.Body, UserQuickCapture.MaxBodyLength);
            var spaceKey = TrimNullable(item.SpaceKey, UserQuickCapture.MaxSpaceKeyLength);
            var createdAt = item.CreatedAt ?? clock.UtcNow;
            var normUrl = QuickCaptureSupport.IsUrlKind(kind) ? QuickCaptureSupport.NormalizeCaptureUrl(body) : null;

            UserQuickCapture? row = null;
            if (item.Id is Guid id && byId.TryGetValue(id, out var byClientId))
            {
                row = byClientId;
            }
            else if (normUrl is not null && byUrl.TryGetValue(normUrl, out var urlRow))
            {
                row = urlRow;
            }

            if (row is not null)
            {
                row.Update(kind, title.Length > 0 ? title : row.Title, body, spaceKey ?? row.SpaceKey, normUrl, createdAt);
                updated = true;
                continue;
            }

            if (existing.Count + added >= MaxCapturesPerUser)
            {
                break;
            }

            var newId = item.Id ?? Guid.NewGuid();
            if (byId.ContainsKey(newId))
            {
                newId = Guid.NewGuid();
            }

            var capture = UserQuickCapture.Create(newId, me, kind, title, body, spaceKey, normUrl, createdAt);
            db.UserQuickCaptures.Add(capture);
            byId[newId] = capture;
            if (normUrl is not null)
            {
                byUrl[normUrl] = capture;
            }

            added++;
        }

        if (added > 0 || updated)
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        return Result<int>.Success(added);
    }

    private static QuickCaptureDto ToDto(UserQuickCapture c) =>
        new(c.Id, c.Kind, c.Title, c.Body, c.SpaceKey, c.CreatedAt);

    private static string Trim(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? "" : value.Trim()[..Math.Min(value.Trim().Length, max)];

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