using Microsoft.EntityFrameworkCore;
using Raavi.Application.Common;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application;

/// <summary>P3.05b / P3.06: optional publish approval, approval request, and playbook task after page request submit.</summary>
public sealed class PageRequestFollowUpService(
    WikiDbContext db,
    SpaceService spaces,
    PublishingService publishing,
    ApprovalService approvals,
    TaskService tasks,
    TaskChecklistService checklists,
    RequestPlaybookService playbooks)
{
    public async Task<IReadOnlyList<string>> RunAsync(string spaceKey, Guid pageId, CancellationToken ct)
    {
        var space = await spaces.LoadAsync(spaceKey, requireView: true, ct).ConfigureAwait(false);
        if (space is null)
        {
            return [];
        }

        var schema = await db.SpacePageFieldSchemas.AsNoTracking().FirstOrDefaultAsync(s => s.SpaceId == space.Space.Id, ct).ConfigureAwait(false);
        if (schema is null)
        {
            return [];
        }

        var notes = new List<string>();
        if (space.Space.RequirePublishApproval)
        {
            var pub = await publishing.PublishAsync(pageId, -1, new PublishRequestBody("Page request", null), ct).ConfigureAwait(false);
            notes.Add(pub.IsSuccess ? $"publish:{pub.Value.Outcome}" : pub.Error!.Code);
        }
        else if (schema.RequestFormRequestApproval)
        {
            var body = new ApprovalRequestBody(
                string.IsNullOrWhiteSpace(schema.RequestFormApprovalNote) ? "Page request" : schema.RequestFormApprovalNote,
                ApprovalMode.Any.ToString(),
                schema.RequestFormApprovalUserIds.ToArray(),
                schema.RequestFormApprovalGroupIds.ToArray(),
                null,
                null);
            var appr = await approvals.RequestAsync(pageId, body, ct).ConfigureAwait(false);
            notes.Add(appr.IsSuccess ? "approval:requested" : appr.Error!.Code);
        }

        var steps = await playbooks.ResolveStepsAsync(schema, ct).ConfigureAwait(false);
        if (steps.Count > 0)
        {
            var page = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == pageId, ct).ConfigureAwait(false);
            if (page is not null)
            {
                var taskRes = await tasks.CreateAsync(
                        spaceKey,
                        new TaskRequest($"Process: {page.Title}", null, null, null, pageId, null, null, null, null, null, null, null, null, null, null),
                        ct)
                    .ConfigureAwait(false);
                if (!taskRes.IsSuccess)
                {
                    notes.Add($"playbook:{taskRes.Error!.Code}");
                }
                else
                {
                    var list = await checklists.CreateChecklistAsync(taskRes.Value.Id, new TaskChecklistWrite("Request playbook", 0), ct).ConfigureAwait(false);
                    if (!list.IsSuccess)
                    {
                        notes.Add($"playbook:{list.Error!.Code}");
                    }
                    else
                    {
                        var order = 0;
                        foreach (var step in steps)
                        {
                            var item = await checklists.AddItemAsync(list.Value!.Id, new TaskChecklistItemWrite(step, false, order++, false), ct).ConfigureAwait(false);
                            if (!item.IsSuccess)
                            {
                                notes.Add($"playbook:{item.Error!.Code}");
                                break;
                            }
                        }

                        if (notes.All(n => !n.StartsWith("playbook:", StringComparison.Ordinal)))
                        {
                            notes.Add($"playbook:task:{taskRes.Value.Id}");
                        }
                    }
                }
            }
        }

        return notes;
    }
}