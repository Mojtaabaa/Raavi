using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

/// <summary>Decision / incident register (EKOS P2.09). Lists pages tagged at creation via system templates.</summary>
public sealed class KnowledgeRecordRegisterService(WikiDbContext db, WikiAuthorizer authz, SpaceService spaces, IClock clock)
{
    public async Task<Result<IReadOnlyList<ContentListItemDto>>> ListAsync(
        string? kind,
        string? spaceKey,
        string? lifecycleStatus,
        int? skip,
        int? take,
        CancellationToken ct)
    {
        string normalizedKind;
        try
        {
            normalizedKind = KnowledgeRecordKinds.Normalize(kind);
        }
        catch (DomainException ex)
        {
            return Result<IReadOnlyList<ContentListItemDto>>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }

        Guid? spaceId = null;
        if (!string.IsNullOrWhiteSpace(spaceKey))
        {
            var space = await spaces.LoadAsync(spaceKey.Trim(), requireView: true, ct).ConfigureAwait(false);
            if (space is null)
            {
                return Result<IReadOnlyList<ContentListItemDto>>.Failure(WikiErrors.SpaceNotFound);
            }

            spaceId = space.Space.Id;
        }

        string? life = null;
        if (!string.IsNullOrWhiteSpace(lifecycleStatus))
        {
            try
            {
                life = GovernanceLifecycles.Normalize(lifecycleStatus);
            }
            catch (DomainException ex)
            {
                return Result<IReadOnlyList<ContentListItemDto>>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
            }
        }

        var s = Math.Max(skip ?? 0, 0);
        var t = Math.Clamp(take ?? 50, 1, 100);
        var now = clock.UtcNow;

        var q = from g in db.ContentGovernance.AsNoTracking()
                join n in db.Nodes.AsNoTracking() on g.Id equals n.Id
                where g.RecordKind == normalizedKind && n.Status == ContentStatus.Current && n.ContentType == "page"
                select new { g, n };

        if (spaceId is { } sid)
        {
            q = q.Where(x => x.n.SpaceId == sid);
        }

        if (life is not null)
        {
            q = q.Where(x => x.g.LifecycleStatus == life);
        }

        var rows = await q.OrderByDescending(x => x.n.UpdatedAt).Skip(s).Take(250).ToListAsync(ct).ConfigureAwait(false);
        var viewable = (await authz.FilterViewableAsync(rows.Select(r => (r.n.Id, r.n.SpaceId)).ToList(), ct).ConfigureAwait(false)).ToHashSet();
        var visible = rows.Where(r => viewable.Contains(r.n.Id)).Take(t).ToList();
        var spaceIds = visible.Select(r => r.n.SpaceId).Distinct().ToList();
        var spaceMap = spaceIds.Count == 0
            ? new Dictionary<Guid, Space>()
            : await db.Spaces.AsNoTracking().Where(sp => spaceIds.Contains(sp.Id)).ToDictionaryAsync(sp => sp.Id, ct).ConfigureAwait(false);

        return Result<IReadOnlyList<ContentListItemDto>>.Success(visible.Select(r =>
        {
            var sp = spaceMap[r.n.SpaceId];
            var reviewDue = r.g.ReviewAt is { } due && due <= now;
            return new ContentListItemDto(
                r.n.Id, r.n.ContentType, r.n.Title, r.n.Slug, r.n.SpaceId, sp.Key, sp.Name, r.n.UpdatedAt,
                r.g.OwnerUserId, r.g.Classification, r.g.LifecycleStatus, r.g.ReviewAt, reviewDue);
        }).ToList());
    }

    /// <summary>Tag legacy pages whose bodies match system template section headings (tenant administrator).</summary>
    public async Task<Result<KnowledgeRecordBackfillResult>> BackfillRecordKindsAsync(CancellationToken ct)
    {
        const int batch = 2000;
        var ids = await (
                from g in db.ContentGovernance.AsNoTracking()
                join n in db.Nodes.AsNoTracking() on g.Id equals n.Id
                where g.RecordKind == null && n.Status == ContentStatus.Current && n.ContentType == "page" && n.CurrentVersionNumber > 0
                orderby n.UpdatedAt descending
                select n.Id)
            .Take(batch)
            .ToListAsync(ct).ConfigureAwait(false);

        var scanned = ids.Count;
        var decision = 0;
        var incident = 0;
        var system = 0;
        var skipped = 0;

        foreach (var contentId in ids)
        {
            var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == contentId, ct).ConfigureAwait(false);
            if (node is null)
            {
                skipped++;
                continue;
            }

            var json = await db.PageVersions.AsNoTracking()
                .Where(v => v.ContentId == contentId && v.VersionNumber == node.CurrentVersionNumber)
                .Select(v => v.ContentJson)
                .FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (json is null)
            {
                skipped++;
                continue;
            }

            RaaviDocument doc;
            try
            {
                doc = RaaviDocument.Parse(json);
            }
            catch (DomainException)
            {
                skipped++;
                continue;
            }

            var kind = KnowledgeRecordHeadingMatcher.InferKind(doc);
            if (kind is null)
            {
                skipped++;
                continue;
            }

            var gov = await db.ContentGovernance.FirstAsync(g => g.Id == contentId, ct).ConfigureAwait(false);
            if (gov.RecordKind is not null)
            {
                continue;
            }

            gov.ApplyRecordKindBackfill(kind);
            if (kind == KnowledgeRecordKinds.Decision)
            {
                decision++;
            }
            else if (kind == KnowledgeRecordKinds.Incident)
            {
                incident++;
            }
            else
            {
                system++;
            }
        }

        if (decision + incident + system > 0)
        {
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        return Result<KnowledgeRecordBackfillResult>.Success(new KnowledgeRecordBackfillResult(decision, incident, system, scanned, skipped));
    }
}