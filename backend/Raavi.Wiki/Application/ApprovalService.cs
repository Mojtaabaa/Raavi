using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Content;
using Raavi.Application.Abstractions.Identity;
using Raavi.Application.Abstractions.Jobs;
using Raavi.Application.Abstractions.Time;
using Raavi.Application.Common;
using Raavi.Domain.Common;
using Raavi.Infrastructure.Messaging;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Domain;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Security;

namespace Raavi.Wiki.Application;

public sealed record ApproverDto(Guid UserId, string? Name, string Decision, string? Comment, DateTimeOffset? DecidedAt, int StepIndex, bool ActiveStep);

public sealed record ApprovalDto(
    Guid Id, Guid ContentId, string ContentTitle, string SpaceKey, string Note, string Mode, string FlowKind, int CurrentStepIndex, string Status, int VersionNumber, int CurrentVersionNumber, bool PageChanged,
    Guid RequestedBy, string? RequestedByName, DateTimeOffset RequestedAt, DateTimeOffset? DueAt, bool Overdue, DateTimeOffset? DecidedAt, IReadOnlyList<ApproverDto> Approvers, bool CanDecide, bool CanCancel);

public sealed record ApprovalStepInput(string? Mode, Guid[]? UserIds, Guid[]? GroupIds);

public sealed record ApprovalRequestBody(string? Note, string? Mode, Guid[]? ApproverIds, Guid[]? ApproverGroupIds, ApprovalStepInput[]? Steps, DateTimeOffset? DueAt);

public sealed record ApprovalDecisionBody(string? Decision, string? Comment);

/// <summary>Outbox payload of approval events: ids and a title snapshot only.</summary>
public sealed record ApprovalEvent(Guid RequestId, Guid SpaceId, Guid ContentId, Guid ActorId, string Title, string Status);

public static class ApprovalEventTypes
{
    public const string Requested = "approval.requested";
    public const string Decided = "approval.decided";
    public const string Reminder = "approval.reminder";
    public const string Overdue = "approval.overdue";
}

public static class ApprovalNotificationKinds
{
    public const string Requested = "approval.requested";
    public const string Approved = "approval.approved";
    public const string Rejected = "approval.rejected";
    public const string Cancelled = "approval.cancelled";
    public const string Reminder = "approval.reminder";
    public const string Overdue = "approval.overdue";
}

/// <summary>Page approvals (Phase 10b+, ADR-032): request, decide, cancel, inbox, sequential chains and group approvers. Notifications come from <see cref="ApprovalNotifier"/>.</summary>
public sealed class ApprovalService(WikiDbContext db, PageService pages, IPrincipalDirectory directory, WikiAuthorizer authz, WikiActor actor, IClock clock, ITenantJobScheduler jobs, IOptionsMonitor<ApprovalOptions> approvalOptions)
{
    public static readonly Error NotFound = new("approval.not_found", "Approval request not found.", ErrorKind.NotFound);
    public static readonly Error NotAnApprover = new("approval.not_approver", "You are not an approver of this request.", ErrorKind.Forbidden);
    public static readonly Error SelfApprover = new("approval.self_approver", "You cannot ask yourself to approve your own request.", ErrorKind.Validation);
    public static readonly Error ApproversInvalid = new("approval.approvers_invalid", $"Choose 1–{ApprovalRequest.MaxApprovers} different approvers who exist and can read the page.", ErrorKind.Validation);
    public static readonly Error TooManyPending = new("approval.already_pending", "This page already has a pending approval request.", ErrorKind.Conflict);

    public async Task<Result<ApprovalDto>> RequestAsync(Guid contentId, ApprovalRequestBody body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var loaded = await pages.LoadAsync(contentId, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<ApprovalDto>.Failure(loaded.Error!);
        }

        var (node, space, provider, rights) = loaded.Value;
        if (!rights.CanEdit)
        {
            return Result<ApprovalDto>.Failure(WikiErrors.Forbidden);
        }

        if (space.Space.Status == SpaceStatus.Archived)
        {
            return Result<ApprovalDto>.Failure(WikiErrors.SpaceArchived);
        }

        if (await db.ApprovalRequests.AnyAsync(r => r.ContentId == contentId && r.Status == ApprovalStatus.Pending, ct).ConfigureAwait(false))
        {
            return Result<ApprovalDto>.Failure(TooManyPending);
        }

        var stepDefs = await NormalizeStepsAsync(body, ct).ConfigureAwait(false);
        if (!stepDefs.IsSuccess)
        {
            return Result<ApprovalDto>.Failure(stepDefs.Error!);
        }

        var expanded = await ExpandStepsAsync(node, space.Space, provider, stepDefs.Value, ct).ConfigureAwait(false);
        if (!expanded.IsSuccess)
        {
            return Result<ApprovalDto>.Failure(expanded.Error!);
        }

        var now = clock.UtcNow;
        ApprovalRequest request;
        try
        {
            request = ApprovalRequest.Create(node.SpaceId, node.Id, node.CurrentVersionNumber, body.Note, stepDefs.Value, body.DueAt, actor.UserId, now);
        }
        catch (DomainException ex)
        {
            return Result<ApprovalDto>.Failure(new Error(ex.Code, ex.Message, ErrorKind.Validation));
        }

        db.ApprovalRequests.Add(request);
        foreach (var userId in expanded.Value[0])
        {
            db.ApprovalAssignments.Add(ApprovalAssignment.Create(request.Id, 0, userId));
        }

        Emit(ApprovalEventTypes.Requested, new ApprovalEvent(request.Id, node.SpaceId, node.Id, actor.UserId, node.Title, request.Status.ToString()), now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        ScheduleReminders(request, now);
        return await GetAsync(request.Id, ct).ConfigureAwait(false);
    }

    public async Task<Result<IReadOnlyList<ApprovalDto>>> ForPageAsync(Guid contentId, CancellationToken ct)
    {
        var loaded = await pages.LoadAsync(contentId, track: false, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<IReadOnlyList<ApprovalDto>>.Failure(loaded.Error!);
        }

        var list = await db.ApprovalRequests.AsNoTracking().Where(r => r.ContentId == contentId).OrderByDescending(r => r.RequestedAt).Take(50).ToListAsync(ct).ConfigureAwait(false);
        return Result<IReadOnlyList<ApprovalDto>>.Success(await ToDtosAsync(list, loaded.Value.Space.CanAdminister, ct).ConfigureAwait(false));
    }

    public async Task<Result<ApprovalDto>> GetAsync(Guid id, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, track: false, ct).ConfigureAwait(false);
        return loaded.IsSuccess
            ? Result<ApprovalDto>.Success((await ToDtosAsync([loaded.Value.Request], loaded.Value.Content.Space.CanAdminister, ct).ConfigureAwait(false))[0])
            : Result<ApprovalDto>.Failure(loaded.Error!);
    }

    /// <summary><c>inbox</c>: requests waiting for my decision. <c>requested</c>: requests I made. Pages I can no longer read are left out.</summary>
    public async Task<Result<IReadOnlyList<ApprovalDto>>> ListAsync(string scope, CancellationToken ct)
    {
        var me = actor.UserId;
        List<ApprovalRequest> requests;
        if (string.Equals(scope, "inbox", StringComparison.OrdinalIgnoreCase))
        {
            requests = await (from a in db.ApprovalAssignments.AsNoTracking()
                              join r in db.ApprovalRequests.AsNoTracking() on a.RequestId equals r.Id
                              where a.UserId == me && a.Decision == ApprovalDecision.Pending && r.Status == ApprovalStatus.Pending && a.StepIndex == r.CurrentStepIndex
                              orderby r.DueAt == null, r.DueAt, r.RequestedAt
                              select r).Take(50).ToListAsync(ct).ConfigureAwait(false);
        }
        else if (string.Equals(scope, "requested", StringComparison.OrdinalIgnoreCase))
        {
            requests = await db.ApprovalRequests.AsNoTracking().Where(r => r.RequestedBy == me).OrderByDescending(r => r.RequestedAt).Take(50).ToListAsync(ct).ConfigureAwait(false);
        }
        else
        {
            return Result<IReadOnlyList<ApprovalDto>>.Failure(new Error("approval.scope_invalid", "The scope must be inbox or requested.", ErrorKind.Validation));
        }

        var visible = new List<ApprovalRequest>();
        foreach (var r in requests)
        {
            var loaded = await pages.LoadAsync(r.ContentId, track: false, ct).ConfigureAwait(false);
            if (loaded.IsSuccess)
            {
                visible.Add(r);
            }
        }

        return Result<IReadOnlyList<ApprovalDto>>.Success(await ToDtosAsync(visible, false, ct).ConfigureAwait(false));
    }

    public async Task<Result<ApprovalDto>> DecideAsync(Guid id, ApprovalDecisionBody body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var loaded = await LoadAsync(id, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<ApprovalDto>.Failure(loaded.Error!);
        }

        var request = loaded.Value.Request;
        if (request.Status != ApprovalStatus.Pending)
        {
            return Result<ApprovalDto>.Failure(new Error("approval.not_pending", "This request has already been decided.", ErrorKind.Conflict));
        }

        var step = request.CurrentStepIndex;
        var assignments = await db.ApprovalAssignments.Where(a => a.RequestId == id).ToListAsync(ct).ConfigureAwait(false);
        var mine = assignments.FirstOrDefault(a => a.UserId == actor.UserId && a.StepIndex == step);
        if (mine is null)
        {
            return Result<ApprovalDto>.Failure(NotAnApprover);
        }

        if (!Enum.TryParse<ApprovalDecision>(body.Decision, true, out var decision) || decision == ApprovalDecision.Pending)
        {
            return Result<ApprovalDto>.Failure(new Error("approval.decision_invalid", "The decision must be Approved or Rejected.", ErrorKind.Validation));
        }

        var now = clock.UtcNow;
        mine.Decide(decision, body.Comment, now);
        var stepAssignments = assignments.Where(a => a.StepIndex == step).ToList();
        var (outcome, _) = request.ResolveStep(stepAssignments, step, now);
        if (outcome == ApprovalResolveOutcome.Finished)
        {
            Emit(ApprovalEventTypes.Decided, new ApprovalEvent(request.Id, request.SpaceId, request.ContentId, actor.UserId, loaded.Value.Content.Node.Title, request.Status.ToString()), now);
        }
        else if (outcome == ApprovalResolveOutcome.AdvancedStep)
        {
            var content = loaded.Value.Content;
            var stepDef = request.Steps[request.CurrentStepIndex];
            var approvers = await ExpandStepApproversAsync(content.Node, content.Space.Space, content.Provider, stepDef, rejectSelfApprover: false, ct).ConfigureAwait(false);
            if (approvers.IsSuccess)
            {
                foreach (var userId in approvers.Value)
                {
                    if (assignments.All(a => a.UserId != userId || a.StepIndex != request.CurrentStepIndex))
                    {
                        db.ApprovalAssignments.Add(ApprovalAssignment.Create(request.Id, request.CurrentStepIndex, userId));
                    }
                }

                Emit(ApprovalEventTypes.Requested, new ApprovalEvent(request.Id, request.SpaceId, request.ContentId, actor.UserId, loaded.Value.Content.Node.Title, request.Status.ToString()), now);
            }
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return await GetAsync(id, ct).ConfigureAwait(false);
    }

    public async Task<Result<ApprovalDto>> CancelAsync(Guid id, CancellationToken ct)
    {
        var loaded = await LoadAsync(id, track: true, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return Result<ApprovalDto>.Failure(loaded.Error!);
        }

        var (request, content) = loaded.Value;
        if (request.RequestedBy != actor.UserId && !content.Space.CanAdminister)
        {
            return Result<ApprovalDto>.Failure(WikiErrors.Forbidden);
        }

        if (request.Status != ApprovalStatus.Pending)
        {
            return Result<ApprovalDto>.Failure(new Error("approval.not_pending", "This request has already been decided.", ErrorKind.Conflict));
        }

        var now = clock.UtcNow;
        request.Cancel(now);
        Emit(ApprovalEventTypes.Decided, new ApprovalEvent(request.Id, request.SpaceId, request.ContentId, actor.UserId, content.Node.Title, request.Status.ToString()), now);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return await GetAsync(id, ct).ConfigureAwait(false);
    }

    /// <summary>A reminder one day before the due date (when that is still ahead) and an overdue notice at the due date. Both re-check the request when they run.</summary>
    private void ScheduleReminders(ApprovalRequest request, DateTimeOffset now)
    {
        if (request.DueAt is not { } due)
        {
            return;
        }

        var lead = Math.Clamp(approvalOptions.CurrentValue.ReminderLeadDays, 0, 30);
        if (lead > 0 && due.AddDays(-lead) > now.AddMinutes(1))
        {
            jobs.Schedule<ApprovalReminderJob, ApprovalReminderArgs>(new ApprovalReminderArgs(request.Id, ApprovalReminderKind.Reminder, due), due.AddDays(-lead));
        }

        jobs.Schedule<ApprovalReminderJob, ApprovalReminderArgs>(new ApprovalReminderArgs(request.Id, ApprovalReminderKind.Overdue, due), due);
    }

    /// <summary>Runs inside <see cref="ApprovalReminderJob"/> (no user): does nothing unless the request is still pending with the same due date.</summary>
    public async Task RunReminderAsync(ApprovalReminderArgs args, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(args);
        var request = await db.ApprovalRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == args.RequestId, ct).ConfigureAwait(false);
        if (request is null || request.Status != ApprovalStatus.Pending || request.DueAt != args.DueAt)
        {
            return;
        }

        var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == request.ContentId, ct).ConfigureAwait(false);
        if (node is null)
        {
            return;
        }

        Emit(args.Kind == ApprovalReminderKind.Overdue ? ApprovalEventTypes.Overdue : ApprovalEventTypes.Reminder, new ApprovalEvent(request.Id, request.SpaceId, request.ContentId, Guid.Empty, node.Title, request.Status.ToString()), clock.UtcNow);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private void Emit(string type, ApprovalEvent payload, DateTimeOffset now) => db.Outbox.Add(OutboxMessage.Create(db.CurrentTenantId, type, payload, now));

    private async Task<bool> CanViewAsync(ContentNode node, Space space, IContentProvider provider, Guid userId, CancellationToken ct)
    {
        var principal = await directory.GetPrincipalAsync(userId, fresh: true, ct).ConfigureAwait(false);
        var spaceRights = await authz.GetSpaceRightsAsync(space, principal, ct).ConfigureAwait(false);
        var rights = await authz.GetContentRightsAsync(node, spaceRights, provider, principal, ct).ConfigureAwait(false);
        return rights.CanView;
    }

    private async Task<Result<(ApprovalRequest Request, LoadedContent Content)>> LoadAsync(Guid id, bool track, CancellationToken ct)
    {
        var request = await (track ? db.ApprovalRequests : db.ApprovalRequests.AsNoTracking()).FirstOrDefaultAsync(r => r.Id == id, ct).ConfigureAwait(false);
        if (request is null)
        {
            return Result<(ApprovalRequest, LoadedContent)>.Failure(NotFound);
        }

        // A request for a page the caller cannot read does not exist for them.
        var content = await pages.LoadAsync(request.ContentId, track: false, ct).ConfigureAwait(false);
        return content.IsSuccess ? Result<(ApprovalRequest, LoadedContent)>.Success((request, content.Value)) : Result<(ApprovalRequest, LoadedContent)>.Failure(NotFound);
    }

    private async Task<IReadOnlyList<ApprovalDto>> ToDtosAsync(List<ApprovalRequest> requests, bool isSpaceAdmin, CancellationToken ct)
    {
        if (requests.Count == 0)
        {
            return [];
        }

        var ids = requests.Select(r => r.Id).ToList();
        var assignments = (await db.ApprovalAssignments.AsNoTracking().Where(a => ids.Contains(a.RequestId)).ToListAsync(ct).ConfigureAwait(false)).ToLookup(a => a.RequestId);
        var contentIds = requests.Select(r => r.ContentId).Distinct().ToList();
        var nodes = await db.Nodes.AsNoTracking().Where(n => contentIds.Contains(n.Id)).ToDictionaryAsync(n => n.Id, ct).ConfigureAwait(false);
        var spaceIds = requests.Select(r => r.SpaceId).Distinct().ToList();
        var keys = await db.Spaces.AsNoTracking().Where(s => spaceIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Key, ct).ConfigureAwait(false);
        var userIds = requests.Select(r => r.RequestedBy).Concat(assignments.SelectMany(g => g).Select(a => a.UserId)).Distinct().ToList();
        var names = await directory.GetUserNamesAsync(userIds, ct).ConfigureAwait(false);
        var now = clock.UtcNow;
        var me = actor.UserId;
        return requests.Select(r =>
        {
            var list = assignments[r.Id].ToList();
            nodes.TryGetValue(r.ContentId, out var node);
            var pending = r.Status == ApprovalStatus.Pending;
            return new ApprovalDto(
                r.Id, r.ContentId, node?.Title ?? string.Empty, keys.GetValueOrDefault(r.SpaceId, string.Empty), r.Note, r.ModeForStep(r.CurrentStepIndex).ToString(), r.FlowKind.ToString(), r.CurrentStepIndex, r.Status.ToString(), r.VersionNumber, node?.CurrentVersionNumber ?? 0,
                node is not null && node.CurrentVersionNumber != r.VersionNumber, r.RequestedBy, names.GetValueOrDefault(r.RequestedBy), r.RequestedAt, r.DueAt, r.IsOverdue(now), r.DecidedAt,
                list.Select(a => new ApproverDto(a.UserId, names.GetValueOrDefault(a.UserId), a.Decision.ToString(), a.Comment, a.DecidedAt, a.StepIndex, pending && a.StepIndex == r.CurrentStepIndex)).ToList(),
                pending && list.Any(a => a.UserId == me && a.Decision == ApprovalDecision.Pending && a.StepIndex == r.CurrentStepIndex), pending && (r.RequestedBy == me || isSpaceAdmin));
        }).ToList();
    }

    private async Task<Result<IReadOnlyList<ApprovalStepDefinition>>> NormalizeStepsAsync(ApprovalRequestBody body, CancellationToken ct)
    {
        var steps = new List<ApprovalStepDefinition>();
        if (body.Steps is { Length: > 0 })
        {
            foreach (var s in body.Steps)
            {
                var mode = ApprovalMode.All;
                if (!string.IsNullOrWhiteSpace(s.Mode) && !Enum.TryParse(s.Mode, true, out mode))
                {
                    return Result<IReadOnlyList<ApprovalStepDefinition>>.Failure(new Error("approval.mode_invalid", "The approval mode must be All or Any.", ErrorKind.Validation));
                }

                steps.Add(new ApprovalStepDefinition(mode, (s.UserIds ?? []).Distinct().ToList(), (s.GroupIds ?? []).Distinct().ToList()));
            }

            return Result<IReadOnlyList<ApprovalStepDefinition>>.Success(steps);
        }

        var modeFlat = ApprovalMode.All;
        if (!string.IsNullOrWhiteSpace(body.Mode) && !Enum.TryParse(body.Mode, true, out modeFlat))
        {
            return Result<IReadOnlyList<ApprovalStepDefinition>>.Failure(new Error("approval.mode_invalid", "The approval mode must be All or Any.", ErrorKind.Validation));
        }

        var users = (body.ApproverIds ?? []).Distinct().ToList();
        var groups = (body.ApproverGroupIds ?? []).Distinct().ToList();
        if (users.Count + groups.Count is 0 or > ApprovalRequest.MaxApprovers)
        {
            return Result<IReadOnlyList<ApprovalStepDefinition>>.Failure(ApproversInvalid);
        }

        if (groups.Count > 0)
        {
            var names = await directory.GetGroupNamesAsync(groups, ct).ConfigureAwait(false);
            if (groups.Any(g => !names.ContainsKey(g)))
            {
                return Result<IReadOnlyList<ApprovalStepDefinition>>.Failure(ApproversInvalid);
            }
        }

        steps.Add(new ApprovalStepDefinition(modeFlat, users, groups));
        return Result<IReadOnlyList<ApprovalStepDefinition>>.Success(steps);
    }

    private async Task<Result<List<List<Guid>>>> ExpandStepsAsync(ContentNode node, Space space, IContentProvider provider, IReadOnlyList<ApprovalStepDefinition> steps, CancellationToken ct)
    {
        var expanded = new List<List<Guid>>();
        foreach (var step in steps)
        {
            var one = await ExpandStepApproversAsync(node, space, provider, step, rejectSelfApprover: true, ct).ConfigureAwait(false);
            if (!one.IsSuccess)
            {
                return Result<List<List<Guid>>>.Failure(one.Error!);
            }

            expanded.Add(one.Value);
        }

        return Result<List<List<Guid>>>.Success(expanded);
    }

    private async Task<Result<List<Guid>>> ExpandStepApproversAsync(ContentNode node, Space space, IContentProvider provider, ApprovalStepDefinition step, bool rejectSelfApprover, CancellationToken ct)
    {
        var ids = step.UserIds.Distinct().ToList();
        ids.AddRange(await directory.GetActiveGroupMemberUserIdsAsync(step.GroupIds, ct).ConfigureAwait(false));
        ids = ids.Distinct().ToList();
        if (ids.Count is 0 or > ApprovalRequest.MaxApprovers)
        {
            return Result<List<Guid>>.Failure(ApproversInvalid);
        }

        if (rejectSelfApprover && ids.Contains(actor.UserId))
        {
            return Result<List<Guid>>.Failure(SelfApprover);
        }

        var names = await directory.GetUserNamesAsync(ids, ct).ConfigureAwait(false);
        foreach (var userId in ids)
        {
            if (!names.ContainsKey(userId) || !await CanViewAsync(node, space, provider, userId, ct).ConfigureAwait(false))
            {
                return Result<List<Guid>>.Failure(ApproversInvalid);
            }
        }

        return Result<List<Guid>>.Success(ids);
    }
}

/// <summary>
/// Outbox handler: tells approvers about a new request and the requester about the outcome (Phase 10b). Idempotent per event and recipient;
/// every recipient's View right on the page is evaluated at that moment.
/// </summary>
public sealed class ApprovalNotifier(WikiDbContext db, WikiAuthorizer authz, IPrincipalDirectory directory, ContentProviderRegistry providers, IClock clock) : IOutboxHandler
{
    public bool CanHandle(string eventType) => eventType is ApprovalEventTypes.Requested or ApprovalEventTypes.Decided or ApprovalEventTypes.Reminder or ApprovalEventTypes.Overdue;

    public async Task HandleAsync(OutboxEvent outboxEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(outboxEvent);
        var ct = cancellationToken;
        var e = outboxEvent.Payload<ApprovalEvent>();
        var request = await db.ApprovalRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == e.RequestId, ct).ConfigureAwait(false);
        var node = await db.Nodes.AsNoTracking().FirstOrDefaultAsync(n => n.Id == e.ContentId, ct).ConfigureAwait(false);
        if (request is null || node is null || node.Status != ContentStatus.Current)
        {
            return;
        }

        string kind;
        List<Guid> recipients;
        if (outboxEvent.Type == ApprovalEventTypes.Requested)
        {
            kind = ApprovalNotificationKinds.Requested;
            recipients = await ActiveApproverIdsAsync(request, ct).ConfigureAwait(false);
        }
        else if (outboxEvent.Type is ApprovalEventTypes.Reminder or ApprovalEventTypes.Overdue)
        {
            var overdue = outboxEvent.Type == ApprovalEventTypes.Overdue;
            kind = overdue ? ApprovalNotificationKinds.Overdue : ApprovalNotificationKinds.Reminder;
            recipients = await ActiveApproverIdsAsync(request, ct).ConfigureAwait(false);
            if (overdue)
            {
                recipients.Add(request.RequestedBy); // the requester learns that nobody has decided in time
                recipients.AddRange(await SpaceAdministratorsAsync(request.SpaceId, ct).ConfigureAwait(false));
            }

            recipients = recipients.Distinct().ToList();
        }
        else
        {
            kind = e.Status switch
            {
                nameof(ApprovalStatus.Approved) => ApprovalNotificationKinds.Approved,
                nameof(ApprovalStatus.Rejected) => ApprovalNotificationKinds.Rejected,
                _ => ApprovalNotificationKinds.Cancelled,
            };
            recipients = kind == ApprovalNotificationKinds.Cancelled
                ? await db.ApprovalAssignments.AsNoTracking().Where(a => a.RequestId == request.Id && a.Decision == ApprovalDecision.Pending).Select(a => a.UserId).ToListAsync(ct).ConfigureAwait(false)
                : [request.RequestedBy];
        }

        recipients.Remove(e.ActorId);
        var space = await db.Spaces.AsNoTracking().FirstAsync(s => s.Id == node.SpaceId, ct).ConfigureAwait(false);
        var provider = providers.Get(node.ContentType);
        var now = clock.UtcNow;
        foreach (var userId in recipients)
        {
            var principal = await directory.GetPrincipalAsync(userId, fresh: true, ct).ConfigureAwait(false);
            var spaceRights = await authz.GetSpaceRightsAsync(space, principal, ct).ConfigureAwait(false);
            var rights = await authz.GetContentRightsAsync(node, spaceRights, provider, principal, ct).ConfigureAwait(false);
            if (!rights.CanView || await db.Notifications.AnyAsync(n => n.EventId == outboxEvent.Id && n.RecipientId == userId, ct).ConfigureAwait(false))
            {
                continue;
            }

            db.Notifications.Add(Notification.Create(outboxEvent.Id, userId, kind, node.SpaceId, node.Id, null, e.ActorId, node.Title, request.Note, false, now));
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private Task<List<Guid>> ActiveApproverIdsAsync(ApprovalRequest request, CancellationToken ct)
    {
        var step = request.FlowKind == ApprovalFlowKind.Sequential ? request.CurrentStepIndex : 0;
        return db.ApprovalAssignments.AsNoTracking()
            .Where(a => a.RequestId == request.Id && a.Decision == ApprovalDecision.Pending && a.StepIndex == step)
            .Select(a => a.UserId)
            .ToListAsync(ct);
    }

    private async Task<List<Guid>> SpaceAdministratorsAsync(Guid spaceId, CancellationToken ct)
    {
        var grants = await db.Grants.AsNoTracking()
            .Where(g => g.Scope == PermissionScope.Space && g.SpaceId == spaceId && g.Action == PermissionAction.ManagePermissions && g.Effect == PermissionEffect.Allow)
            .ToListAsync(ct).ConfigureAwait(false);
        var users = grants.Where(g => g.SubjectType == PermissionSubjectType.User && g.SubjectId is { }).Select(g => g.SubjectId!.Value).ToList();
        var groups = grants.Where(g => g.SubjectType == PermissionSubjectType.Group && g.SubjectId is { }).Select(g => g.SubjectId!.Value).ToList();
        users.AddRange(await directory.GetActiveGroupMemberUserIdsAsync(groups, ct).ConfigureAwait(false));
        return users.Distinct().ToList();
    }
}

public enum ApprovalReminderKind
{
    Reminder = 1,
    Overdue = 2,
}

public sealed record ApprovalReminderArgs(Guid RequestId, ApprovalReminderKind Kind, DateTimeOffset DueAt);

/// <summary>Tenant job behind the approval reminders and overdue notices (Phase 10c).</summary>
public sealed class ApprovalReminderJob(ApprovalService approvals) : ITenantJob<ApprovalReminderArgs>
{
    public Task ExecuteAsync(ApprovalReminderArgs args, CancellationToken cancellationToken) => approvals.RunReminderAsync(args, cancellationToken);
}
