namespace ContractWatch.Application.Common;

public sealed class ContractWatchOptions
{
    public const string SectionName = "ContractWatch";

    /// <summary>
    /// Time zone used to decide what "today" is for contract dates (IANA or Windows id).
    /// A contract ending on 2026-12-31 renews or expires when that day is over in this zone.
    /// </summary>
    public string BusinessTimeZone { get; set; } = "UTC";

    /// <summary>
    /// How many days before its notice deadline a contract enters its notice window
    /// (the point at which <c>ContractEnteredNoticeWindow</c> is raised).
    /// </summary>
    public int NoticeWindowLeadDays { get; set; } = 30;
}
