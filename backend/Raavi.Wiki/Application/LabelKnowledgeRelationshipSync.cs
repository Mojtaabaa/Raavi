using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

public sealed record LabelRelationshipBackfillResult(int EdgesUpserted, int OrphansRemoved, int PairsScanned);

/// <summary>Projects page↔label assignments into <see cref="KnowledgeRelationship"/> (System origin, EKOS-1.4).</summary>
public sealed class LabelKnowledgeRelationshipSync(WikiDbContext db, IClock clock)
{
    public async Task UpsertAsync(Guid contentId, string labelSlug, string? displayName, Guid actorId, CancellationToken ct)
    {
        var slug = (labelSlug ?? string.Empty).Trim();
        if (contentId == Guid.Empty || slug.Length is 0 or > KnowledgeRelationship.MaxExternalKeyLength)
        {
            return;
        }

        if (!await db.Nodes.AsNoTracking().AnyAsync(n => n.Id == contentId, ct).ConfigureAwait(false))
        {
            return;
        }

        var title = string.IsNullOrWhiteSpace(displayName) ? slug : displayName.Trim();
        if (title.Length > KnowledgeRelationship.MaxTitleLength)
        {
            title = title[..KnowledgeRelationship.MaxTitleLength];
        }

        var existing = await db.KnowledgeRelationships.FirstOrDefaultAsync(
            r => r.SourceContentId == contentId
                 && r.Origin == KnowledgeRelationshipOrigins.SystemGenerated
                 && r.RelationshipType == KnowledgeRelationshipTypes.TaggedWith
                 && r.TargetKind == KnowledgeTargetKinds.Label
                 && r.TargetExternalKey == slug,
            ct).ConfigureAwait(false);
        if (existing is not null)
        {
            if (string.Equals(existing.TargetTitle ?? string.Empty, title, StringComparison.Ordinal))
            {
                return;
            }

            db.KnowledgeRelationships.Remove(existing);
        }

        KnowledgeRelationship edge;
        try
        {
            edge = KnowledgeRelationship.Create(
                contentId,
                KnowledgeRelationshipTypes.TaggedWith,
                KnowledgeTargetKinds.Label,
                null,
                slug,
                title,
                KnowledgeRelationshipOrigins.SystemGenerated,
                null,
                actorId,
                clock.UtcNow);
        }
        catch (DomainException)
        {
            return;
        }

        db.KnowledgeRelationships.Add(edge);
    }

    public async Task RemoveAsync(Guid contentId, string labelSlug, CancellationToken ct)
    {
        var slug = (labelSlug ?? string.Empty).Trim();
        if (contentId == Guid.Empty || slug.Length == 0)
        {
            return;
        }

        var edges = await db.KnowledgeRelationships
            .Where(r => r.SourceContentId == contentId
                        && r.Origin == KnowledgeRelationshipOrigins.SystemGenerated
                        && r.RelationshipType == KnowledgeRelationshipTypes.TaggedWith
                        && r.TargetKind == KnowledgeTargetKinds.Label
                        && r.TargetExternalKey == slug)
            .ToListAsync(ct).ConfigureAwait(false);
        if (edges.Count > 0)
        {
            db.KnowledgeRelationships.RemoveRange(edges);
        }
    }

    public async Task<Result<LabelRelationshipBackfillResult>> BackfillAsync(CancellationToken ct)
    {
        var pairs = await (
            from cl in db.ContentLabels.AsNoTracking()
            join l in db.Labels.AsNoTracking() on cl.LabelId equals l.Id
            where l.ArchivedAt == null
            select new { cl.ContentId, Slug = l.Slug, l.DisplayName, cl.CreatedBy }).ToListAsync(ct).ConfigureAwait(false);

        var upserted = 0;
        foreach (var p in pairs)
        {
            await UpsertAsync(p.ContentId, p.Slug, p.DisplayName, p.CreatedBy, ct).ConfigureAwait(false);
            upserted++;
        }

        var orphanIds = await db.KnowledgeRelationships
            .Where(r => r.Origin == KnowledgeRelationshipOrigins.SystemGenerated
                        && r.RelationshipType == KnowledgeRelationshipTypes.TaggedWith
                        && r.TargetKind == KnowledgeTargetKinds.Label
                        && r.TargetExternalKey != null)
            .Select(r => new { r.Id, r.SourceContentId, r.TargetExternalKey })
            .ToListAsync(ct).ConfigureAwait(false);

        var pairSet = pairs.Select(p => (p.ContentId, p.Slug)).ToHashSet();
        var toRemove = orphanIds.Where(o => !pairSet.Contains((o.SourceContentId, o.TargetExternalKey!))).Select(o => o.Id).ToList();
        if (toRemove.Count > 0)
        {
            var rows = await db.KnowledgeRelationships.Where(r => toRemove.Contains(r.Id)).ToListAsync(ct).ConfigureAwait(false);
            db.KnowledgeRelationships.RemoveRange(rows);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return Result<LabelRelationshipBackfillResult>.Success(new LabelRelationshipBackfillResult(upserted, toRemove.Count, pairs.Count));
    }
}