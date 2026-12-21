using Raavi.Domain.Common;

namespace Raavi.Wiki.Domain;

/// <summary>Monotonic per-tenant task number allocator (Task Management 2.0).</summary>
public sealed class TaskNumberSequence : Entity, ITenantOwned
{
    private TaskNumberSequence() { }

    public Guid TenantId { get; private set; }

    public int NextNumber { get; private set; } = 1;

    public static TaskNumberSequence CreateInitial() => new();

    public int TakeNext() => NextNumber++;
}