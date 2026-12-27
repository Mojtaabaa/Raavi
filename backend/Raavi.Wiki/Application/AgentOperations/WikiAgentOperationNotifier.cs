using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Time;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;

namespace Raavi.Wiki.Application.AgentOperations;

/// <summary>In-app notifications for agent operations. Recipient is always the requester (ADR-061 requester-only approval).</summary>
public sealed class WikiAgentOperationNotifier(WikiDbContext db, IClock clock, ILogger<WikiAgentOperationNotifier> log) : IAgentOperationNotifier
{
    public async Task NotifyLifecycleAsync(AgentOperationNotificationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            var resolved = await ResolveContextAsync(request.Preview, cancellationToken).ConfigureAwait(false);
            if (resolved is null)
            {
                return;
            }

            var (spaceId, contentId) = resolved.Value;
            var recipient = request.RequestedByUserId;
            var eventId = EventIdFor(request.OperationId, request.Phase);
            if (await db.Notifications.AnyAsync(n => n.EventId == eventId && n.RecipientId == recipient, cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            var kind = AgentNotificationKinds.ForPhase(request.Phase);
            var excerpt = BuildExcerpt(request);
            var now = clock.UtcNow;
            db.Notifications.Add(Notification.Create(eventId, recipient, kind, spaceId, contentId, null, request.ActorUserId, request.Summary, excerpt, email: false, now));
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
#pragma warning disable CA1848
            log.LogWarning(ex, "Agent operation notification skipped for {OperationId} phase {Phase}", request.OperationId, request.Phase);
#pragma warning restore CA1848
        }
    }

    private static string BuildExcerpt(AgentOperationNotificationRequest request)
    {
        var parts = new List<string> { request.OperationType };
        if (request.ErrorCode is { Length: > 0 } code)
        {
            parts.Add(code);
        }

        return string.Join(" · ", parts);
    }

    private async Task<(Guid SpaceId, Guid? ContentId)?> ResolveContextAsync(JsonElement preview, CancellationToken ct)
    {
        Guid? pageId = null;
        string? spaceKey = null;
        if (preview.ValueKind == JsonValueKind.Object)
        {
            if (preview.TryGetProperty("pageId", out var p) && p.ValueKind == JsonValueKind.String && Guid.TryParse(p.GetString(), out var pid))
            {
                pageId = pid;
            }

            if (preview.TryGetProperty("spaceKey", out var sk) && sk.ValueKind == JsonValueKind.String)
            {
                spaceKey = sk.GetString();
            }
        }

        if (pageId is { } id)
        {
            var node = await db.Nodes.AsNoTracking().Where(n => n.Id == id).Select(n => new { n.SpaceId }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (node is not null)
            {
                return (node.SpaceId, id);
            }
        }

        if (!string.IsNullOrWhiteSpace(spaceKey))
        {
            var space = await db.Spaces.AsNoTracking().Where(s => s.Key == Space.NormalizeKey(spaceKey)).Select(s => new { s.Id }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (space is not null)
            {
                return (space.Id, null);
            }
        }

        if (preview.TryGetProperty("eventId", out var ev) && ev.ValueKind == JsonValueKind.String && Guid.TryParse(ev.GetString(), out var eid))
        {
            var ctx = await db.CalendarEvents.AsNoTracking().Where(c => c.Id == eid).Select(c => new { c.SpaceId }).FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (ctx?.SpaceId is { } sid)
            {
                return (sid, null);
            }
        }

        return null;
    }

    private static Guid EventIdFor(Guid operationId, string phase)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{operationId:N}:{phase}"));
        Span<byte> g = stackalloc byte[16];
        bytes.AsSpan(0, 16).CopyTo(g);
        return new Guid(g);
    }
}