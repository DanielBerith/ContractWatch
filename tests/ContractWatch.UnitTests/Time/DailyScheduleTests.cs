using ContractWatch.Infrastructure.Jobs;

namespace ContractWatch.UnitTests.Time;

public class DailyScheduleTests
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    private static DateTimeOffset Utc(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);

    [Fact]
    public void Runs_later_today_when_the_time_has_not_passed()
    {
        var next = DailySchedule.NextOccurrence(Utc(2026, 6, 1, 10, 0), new TimeOnly(12, 0), TimeZoneInfo.Utc);

        Assert.Equal(Utc(2026, 6, 1, 12, 0), next);
    }

    [Fact]
    public void Runs_tomorrow_when_the_time_has_passed_or_is_now()
    {
        Assert.Equal(Utc(2026, 6, 2, 0, 5), DailySchedule.NextOccurrence(Utc(2026, 6, 1, 10, 0), new TimeOnly(0, 5), TimeZoneInfo.Utc));
        Assert.Equal(Utc(2026, 6, 2, 0, 5), DailySchedule.NextOccurrence(Utc(2026, 6, 1, 0, 5), new TimeOnly(0, 5), TimeZoneInfo.Utc));
    }

    [Fact]
    public void Uses_local_midnight_in_the_business_time_zone()
    {
        // 23:00 in Berlin (UTC+2 in summer); 00:05 Berlin time is 22:05 UTC the same day.
        var next = DailySchedule.NextOccurrence(Utc(2026, 6, 1, 21, 0), new TimeOnly(0, 5), Berlin);

        Assert.Equal(Utc(2026, 6, 1, 22, 5), next);
    }

    [Fact]
    public void Skips_over_a_daylight_saving_gap()
    {
        // On 2026-03-29 Berlin clocks jump from 02:00 to 03:00, so 02:30 does not exist.
        var next = DailySchedule.NextOccurrence(Utc(2026, 3, 28, 23, 0), new TimeOnly(2, 30), Berlin);

        Assert.Equal(Utc(2026, 3, 29, 1, 0), next); // 03:00 local, UTC+2
    }
}
