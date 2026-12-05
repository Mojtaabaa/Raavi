namespace Raavi.Agents;

public sealed class AgentsOptions
{
    public const string Section = "Raavi:Agents";

    /// <summary>Default time-to-live for pending operations (minutes).</summary>
    public int DefaultTtlMinutes { get; set; } = 60;

    public int MaxTtlMinutes { get; set; } = 24 * 60;
}