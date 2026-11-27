namespace ContractWatch.Infrastructure.Jobs;

public sealed class LifecycleJobOptions
{
    public const string SectionName = "ContractWatch:LifecycleJob";

    public bool Enabled { get; set; } = true;

    /// <summary>Also run once at startup, so downtime over a run time is caught up immediately.</summary>
    public bool RunOnStartup { get; set; } = true;

    /// <summary>Time of day, in the business time zone, for the daily run.</summary>
    public TimeOnly DailyRunTime { get; set; } = new(0, 5);
}
