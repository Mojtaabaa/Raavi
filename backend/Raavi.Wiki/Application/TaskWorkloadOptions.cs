namespace Raavi.Wiki.Application;

/// <summary>Default capacity model for task workload (<c>Raavi:Tasks:Workload</c>).</summary>
public sealed class TaskWorkloadOptions
{
    public const string Section = "Raavi:Tasks:Workload";

    /// <summary>Minutes of capacity per working day (default 8h).</summary>
    public int DailyCapacityMinutes { get; set; } = 480;

    /// <summary>ISO weekdays with capacity: 1=Monday … 7=Sunday.</summary>
    public int[] WorkingDays { get; set; } = [1, 2, 3, 4, 5];

    /// <summary>Calendar dates (yyyy-MM-dd) with zero capacity.</summary>
    public string[] Holidays { get; set; } = [];

    public int MaxWindowDays { get; set; } = 90;
}