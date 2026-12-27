namespace Raavi.Wiki.Application;

/// <summary>Global approval settings (<c>Raavi:Approvals</c> in sandbox config).</summary>
public sealed class ApprovalOptions
{
    public const string Section = "Raavi:Approvals";

    /// <summary>How many days before <c>dueAt</c> to send a reminder (0 disables the reminder).</summary>
    public int ReminderLeadDays { get; set; } = 1;
}