using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

public enum ApprovalMode
{
    /// <summary>Every approver must approve.</summary>
    All = 1,

    /// <summary>The first approval is enough.</summary>
    Any = 2,
}

public enum ApprovalFlowKind
{
    /// <summary>One step of approvers (legacy flat list or a single configured step).</summary>
    Parallel = 1,

    /// <summary>Steps run in order; the next step starts only when the current one succeeds.</summary>
    Sequential = 2,
}

public enum ApprovalStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4,
}

public enum ApprovalDecision
{
    Pending = 0,
    Approved = 1,
    Rejected = 2,
}

public enum ApprovalResolveOutcome
{
    StillPending = 0,
    AdvancedStep = 1,
    Finished = 2,
}

/// <summary>Definition of one step in a chain (stored on the request; groups are expanded into assignments at activation time).</summary>
public sealed record ApprovalStepDefinition(ApprovalMode Mode, IReadOnlyList<Guid> UserIds, IReadOnlyList<Guid> GroupIds);

internal static class ApprovalStepsJson
{
    private sealed record StepDto(string Mode, Guid[] UserIds, Guid[] GroupIds);

    public static string Serialize(IReadOnlyList<ApprovalStepDefinition> steps) =>
        JsonSerializer.Serialize(steps.Select(s => new StepDto(s.Mode.ToString(), s.UserIds.ToArray(), s.GroupIds.ToArray())).ToArray(), WorkflowJson.Options);

    public static IReadOnlyList<ApprovalStepDefinition> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        var dtos = JsonSerializer.Deserialize<StepDto[]>(json, WorkflowJson.Options) ?? [];
        var list = new List<ApprovalStepDefinition>();
        foreach (var dto in dtos)
        {
            if (!Enum.TryParse<ApprovalMode>(dto.Mode, true, out var mode))
            {
                throw new DomainException("approval.steps_invalid", "Each step needs a mode of All or Any.");
            }

            list.Add(new ApprovalStepDefinition(mode, dto.UserIds ?? [], dto.GroupIds ?? []));
        }

        return list;
    }
}

/// <summary>
/// A request to have named people approve a page as it is now (Phase 10b). Independent of publishing (ADR-019): it records a decision, it does
/// not publish anything. One rejection ends the request; otherwise it is approved when all (mode <c>All</c>) or any one (mode <c>Any</c>) of the
/// active step approvers approved. Sequential chains advance <see cref="CurrentStepIndex"/> when a step completes.
/// </summary>
public sealed class ApprovalRequest : Entity, ITenantOwned
{
    public const int MaxNoteLength = 500;
    public const int MaxCommentLength = 1000;
    public const int MaxApprovers = 10;
    public const int MaxSteps = 5;
    public const int MaxStepsJsonLength = 8000;

    private ApprovalRequest() { }

    public Guid TenantId { get; private set; }

    public Guid SpaceId { get; private set; }

    public Guid ContentId { get; private set; }

    public string Note { get; private set; } = string.Empty;

    /// <summary>Mode of the only step when <see cref="FlowKind"/> is <see cref="ApprovalFlowKind.Parallel"/>.</summary>
    public ApprovalMode Mode { get; private set; }

    public ApprovalFlowKind FlowKind { get; private set; } = ApprovalFlowKind.Parallel;

    public int CurrentStepIndex { get; private set; }

    /// <summary>Serialized <see cref="ApprovalStepDefinition"/> list when <see cref="FlowKind"/> is <see cref="ApprovalFlowKind.Sequential"/>.</summary>
    public string? StepsJson { get; private set; }

    public ApprovalStatus Status { get; private set; } = ApprovalStatus.Pending;

    /// <summary>Version of the page the approvers were asked about (0 for a page that has no published version yet).</summary>
    public int VersionNumber { get; private set; }

    public Guid RequestedBy { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public DateTimeOffset? DueAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public int Revision { get; private set; } = 1;

    [NotMapped]
    public IReadOnlyList<ApprovalStepDefinition> Steps => ApprovalStepsJson.Deserialize(StepsJson);

    public static ApprovalRequest Create(
        Guid spaceId,
        Guid contentId,
        int versionNumber,
        string? note,
        IReadOnlyList<ApprovalStepDefinition> steps,
        DateTimeOffset? dueAt,
        Guid requestedBy,
        DateTimeOffset now)
    {
        var n = (note ?? string.Empty).Trim();
        if (n.Length > MaxNoteLength || n.Any(c => char.IsControl(c) && c is not ('\n' or '\t')))
        {
            throw new DomainException("approval.note_invalid", $"The note is limited to {MaxNoteLength} characters.");
        }

        if (steps.Count is 0 or > MaxSteps)
        {
            throw new DomainException("approval.steps_invalid", $"Choose 1–{MaxSteps} steps.");
        }

        foreach (var step in steps)
        {
            if (!Enum.IsDefined(step.Mode))
            {
                throw new DomainException("approval.mode_invalid", "The approval mode must be All or Any.");
            }

            var count = step.UserIds.Count + step.GroupIds.Count;
            if (count is 0 or > MaxApprovers)
            {
                throw new DomainException("approval.approvers_invalid", $"Each step needs 1–{MaxApprovers} approvers or groups.");
            }
        }

        if (dueAt is { } due && (due <= now || due > now.AddYears(1)))
        {
            throw new DomainException("approval.due_invalid", "The due date must be in the future and within a year.");
        }

        var flow = steps.Count > 1 ? ApprovalFlowKind.Sequential : ApprovalFlowKind.Parallel;
        var json = flow == ApprovalFlowKind.Sequential ? ApprovalStepsJson.Serialize(steps) : null;
        if (json is { Length: > MaxStepsJsonLength })
        {
            throw new DomainException("approval.steps_invalid", "The approval chain is too large.");
        }

        return new ApprovalRequest
        {
            SpaceId = spaceId,
            ContentId = contentId,
            VersionNumber = versionNumber,
            Note = n,
            Mode = steps[0].Mode,
            FlowKind = flow,
            CurrentStepIndex = 0,
            StepsJson = json,
            DueAt = dueAt,
            RequestedBy = requestedBy,
            RequestedAt = now,
        };
    }

    public ApprovalMode ModeForStep(int stepIndex)
    {
        if (FlowKind == ApprovalFlowKind.Parallel)
        {
            return Mode;
        }

        var steps = Steps;
        if (stepIndex < 0 || stepIndex >= steps.Count)
        {
            throw new DomainException("approval.steps_invalid", "The approval step is invalid.");
        }

        return steps[stepIndex].Mode;
    }

    public bool IsOverdue(DateTimeOffset now) => Status == ApprovalStatus.Pending && DueAt is { } d && d < now;

    /// <summary>Recomputes the outcome for the active step after a decision.</summary>
    public (ApprovalResolveOutcome Outcome, ApprovalStatus? FinalStatus) ResolveStep(
        IReadOnlyCollection<ApprovalAssignment> stepAssignments,
        int stepIndex,
        DateTimeOffset now)
    {
        if (Status != ApprovalStatus.Pending)
        {
            return (ApprovalResolveOutcome.StillPending, null);
        }

        if (stepAssignments.Any(a => a.StepIndex != stepIndex))
        {
            throw new DomainException("approval.steps_invalid", "Assignments do not match the active step.");
        }

        Revision++;
        var mode = ModeForStep(stepIndex);
        if (stepAssignments.Any(a => a.Decision == ApprovalDecision.Rejected))
        {
            Status = ApprovalStatus.Rejected;
            DecidedAt = now;
            return (ApprovalResolveOutcome.Finished, ApprovalStatus.Rejected);
        }

        var stepDone = mode == ApprovalMode.Any
            ? stepAssignments.Any(a => a.Decision == ApprovalDecision.Approved)
            : stepAssignments.Count > 0 && stepAssignments.All(a => a.Decision == ApprovalDecision.Approved);
        if (!stepDone)
        {
            return (ApprovalResolveOutcome.StillPending, null);
        }

        if (FlowKind == ApprovalFlowKind.Sequential && stepIndex < Steps.Count - 1)
        {
            CurrentStepIndex = stepIndex + 1;
            return (ApprovalResolveOutcome.AdvancedStep, null);
        }

        Status = ApprovalStatus.Approved;
        DecidedAt = now;
        return (ApprovalResolveOutcome.Finished, ApprovalStatus.Approved);
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status != ApprovalStatus.Pending)
        {
            throw new DomainException("approval.not_pending", "This request has already been decided.");
        }

        Revision++;
        Status = ApprovalStatus.Cancelled;
        DecidedAt = now;
    }
}

/// <summary>One approver's slot in a request (a step in a chain may activate later).</summary>
public sealed class ApprovalAssignment : ITenantOwned
{
    private ApprovalAssignment() { }

    public Guid TenantId { get; private set; }

    public Guid RequestId { get; private set; }

    public int StepIndex { get; private set; }

    public Guid UserId { get; private set; }

    public ApprovalDecision Decision { get; private set; }

    public string? Comment { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public static ApprovalAssignment Create(Guid requestId, int stepIndex, Guid userId) => new() { RequestId = requestId, StepIndex = stepIndex, UserId = userId };

    public void Decide(ApprovalDecision decision, string? comment, DateTimeOffset now)
    {
        if (decision is not (ApprovalDecision.Approved or ApprovalDecision.Rejected))
        {
            throw new DomainException("approval.decision_invalid", "The decision must be Approve or Reject.");
        }

        if (Decision != ApprovalDecision.Pending)
        {
            throw new DomainException("approval.already_decided", "You have already decided on this request.");
        }

        var c = (comment ?? string.Empty).Trim();
        if (c.Length > ApprovalRequest.MaxCommentLength || c.Any(ch => char.IsControl(ch) && ch is not ('\n' or '\t')))
        {
            throw new DomainException("approval.comment_invalid", $"The comment is limited to {ApprovalRequest.MaxCommentLength} characters.");
        }

        if (decision == ApprovalDecision.Rejected && c.Length == 0)
        {
            throw new DomainException("approval.comment_required", "A rejection needs a comment.");
        }

        Decision = decision;
        Comment = c.Length == 0 ? null : c;
        DecidedAt = now;
    }
}