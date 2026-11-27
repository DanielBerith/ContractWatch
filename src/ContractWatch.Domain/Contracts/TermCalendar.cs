namespace ContractWatch.Domain.Contracts;

/// <summary>
/// Pure calendar arithmetic for contract terms. Every date is an inclusive calendar date:
/// a term ending on 2026-12-31 is in force for the whole of that day.
/// </summary>
public static class TermCalendar
{
    /// <summary>
    /// The last day on which notice can be given: the term end date minus the notice period.
    /// </summary>
    public static DateOnly NoticeDeadline(DateOnly termEndDate, int noticePeriodDays)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(noticePeriodDays);
        return termEndDate.AddDays(-noticePeriodDays);
    }

    /// <summary>
    /// The day of the month on which renewal terms start, taken from the day after the term end
    /// that the user entered. A term ending on Jan 31 gives anchor day 1 (terms run month-end to
    /// month-end); a term ending on Jan 30 gives anchor day 31.
    /// </summary>
    public static int AnchorDayFor(DateOnly termEndDate) => termEndDate.AddDays(1).Day;

    /// <summary>
    /// The end date of the term that follows <paramref name="currentTermEnd"/>.
    /// </summary>
    /// <remarks>
    /// The next term starts the day after the current one ends and runs for
    /// <paramref name="renewalLengthMonths"/> months: the term after it starts on the anchor day
    /// of the target month (clamped to the length of that month), and this term ends the day before.
    /// Keeping the anchor day, instead of chaining <c>AddMonths</c> on the previous end date,
    /// prevents month-end drift: Jan 30 -> Feb 27 -> Mar 30 -> Apr 29,
    /// rather than Jan 30 -> Feb 28 -> Mar 28 -> Apr 28.
    /// </remarks>
    public static DateOnly NextTermEnd(DateOnly currentTermEnd, int renewalLengthMonths, int anchorDay)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(renewalLengthMonths, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(anchorDay, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(anchorDay, 31);

        var nextTermStart = currentTermEnd.AddDays(1);
        var followingTermMonth = new DateOnly(nextTermStart.Year, nextTermStart.Month, 1).AddMonths(renewalLengthMonths);
        var followingTermStartDay = Math.Min(anchorDay, DateTime.DaysInMonth(followingTermMonth.Year, followingTermMonth.Month));
        var followingTermStart = new DateOnly(followingTermMonth.Year, followingTermMonth.Month, followingTermStartDay);

        return followingTermStart.AddDays(-1);
    }
}
