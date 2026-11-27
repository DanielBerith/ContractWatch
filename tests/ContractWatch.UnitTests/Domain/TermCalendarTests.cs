namespace ContractWatch.UnitTests.Domain;

public class TermCalendarTests
{
    [Theory]
    [InlineData("2026-12-31", 30, "2026-12-01")]
    [InlineData("2026-12-31", 0, "2026-12-31")] // no notice period: deadline is the end date itself
    [InlineData("2027-01-10", 15, "2026-12-26")] // crosses a year boundary
    [InlineData("2026-03-31", 90, "2025-12-31")] // crosses a year boundary and a short February
    [InlineData("2024-03-30", 30, "2024-02-29")] // lands on a leap day
    [InlineData("2025-03-30", 30, "2025-02-28")] // same dates in a non-leap year
    [InlineData("2024-03-01", 1, "2024-02-29")]
    [InlineData("2025-03-01", 1, "2025-02-28")]
    public void Notice_deadline_is_end_date_minus_notice_period(string endDate, int noticeDays, string expected)
    {
        Assert.Equal(D(expected), TermCalendar.NoticeDeadline(D(endDate), noticeDays));
    }

    [Theory]
    [InlineData("2025-01-31", 1)] // term ends at month end -> next terms start on the 1st
    [InlineData("2025-02-28", 1)]
    [InlineData("2024-02-29", 1)]
    [InlineData("2025-01-30", 31)]
    [InlineData("2024-02-28", 29)] // leap year: the day after Feb 28 is Feb 29
    [InlineData("2025-06-14", 15)]
    public void Anchor_day_is_the_day_after_the_term_end(string endDate, int expectedAnchorDay)
    {
        Assert.Equal(expectedAnchorDay, TermCalendar.AnchorDayFor(D(endDate)));
    }

    [Theory]
    // Month-end terms stay on month ends.
    [InlineData("2025-01-31", 1, "2025-02-28")]
    [InlineData("2024-01-31", 1, "2024-02-29")] // leap February
    [InlineData("2025-02-28", 1, "2025-03-31")] // February month end -> March month end, not March 28
    [InlineData("2025-04-30", 1, "2025-05-31")]
    [InlineData("2025-08-31", 6, "2026-02-28")]
    [InlineData("2025-11-30", 3, "2026-02-28")]
    // Year boundaries.
    [InlineData("2025-12-31", 2, "2026-02-28")]
    [InlineData("2023-12-31", 2, "2024-02-29")]
    // Annual terms around leap years.
    [InlineData("2027-02-28", 12, "2028-02-29")] // term running Mar 1 - end of Feb includes the leap day
    [InlineData("2024-02-29", 12, "2025-02-28")] // a leap-day end date rolls back to Feb 28
    // Mid-month anniversaries are unaffected by month lengths.
    [InlineData("2025-06-15", 12, "2026-06-15")]
    [InlineData("2026-03-14", 24, "2028-03-14")]
    // Anniversary on the 31st, clamped in February.
    [InlineData("2025-01-30", 1, "2025-02-27")]
    public void Next_term_end_for_a_first_renewal(string currentEnd, int renewalMonths, string expected)
    {
        var end = D(currentEnd);

        var next = TermCalendar.NextTermEnd(end, renewalMonths, TermCalendar.AnchorDayFor(end));

        Assert.Equal(D(expected), next);
    }

    [Fact]
    public void Monthly_renewals_anchored_on_the_31st_do_not_drift()
    {
        // Chaining AddMonths would give Feb 28, Mar 28, Apr 28 ... and end the year on Jan 28.
        var end = D("2025-01-30");
        var anchor = TermCalendar.AnchorDayFor(end);

        var ends = Enumerable.Range(0, 12).Select(_ => end = TermCalendar.NextTermEnd(end, 1, anchor)).ToList();

        string[] expected =
        [
            "2025-02-27", "2025-03-30", "2025-04-29", "2025-05-30", "2025-06-29", "2025-07-30",
            "2025-08-30", "2025-09-29", "2025-10-30", "2025-11-29", "2025-12-30", "2026-01-30",
        ];
        Assert.Equal(expected.Select(D), ends);
    }

    [Fact]
    public void Monthly_month_end_renewals_follow_month_ends_through_a_leap_year()
    {
        var end = D("2023-12-31");
        var anchor = TermCalendar.AnchorDayFor(end);

        var ends = Enumerable.Range(0, 4).Select(_ => end = TermCalendar.NextTermEnd(end, 1, anchor)).ToList();

        Assert.Equal(new[] { "2024-01-31", "2024-02-29", "2024-03-31", "2024-04-30" }.Select(D), ends);
    }

    [Fact]
    public void Annual_renewals_ending_in_february_pick_up_the_leap_day_and_drop_it_again()
    {
        var end = D("2025-02-28");
        var anchor = TermCalendar.AnchorDayFor(end);

        var ends = Enumerable.Range(0, 4).Select(_ => end = TermCalendar.NextTermEnd(end, 12, anchor)).ToList();

        Assert.Equal(new[] { "2026-02-28", "2027-02-28", "2028-02-29", "2029-02-28" }.Select(D), ends);
    }

    [Fact]
    public void Anchor_day_29_survives_a_leap_february()
    {
        var end = D("2024-01-28");
        var anchor = TermCalendar.AnchorDayFor(end); // 29

        var ends = Enumerable.Range(0, 3).Select(_ => end = TermCalendar.NextTermEnd(end, 1, anchor)).ToList();

        Assert.Equal(new[] { "2024-02-28", "2024-03-28", "2024-04-28" }.Select(D), ends);
    }

    [Fact]
    public void Invalid_arguments_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TermCalendar.NoticeDeadline(D("2026-01-01"), -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TermCalendar.NextTermEnd(D("2026-01-01"), 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TermCalendar.NextTermEnd(D("2026-01-01"), 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => TermCalendar.NextTermEnd(D("2026-01-01"), 1, 32));
    }
}
