using ContractWatch.Application.Common;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace ContractWatch.UnitTests.Time;

public class BusinessClockTests
{
    [Theory]
    [InlineData("UTC", "2026-12-31")]
    [InlineData("Europe/Berlin", "2027-01-01")] // UTC+1: already past midnight
    [InlineData("America/New_York", "2026-12-31")] // UTC-5: still the evening before
    public void Today_is_the_calendar_date_in_the_business_time_zone(string timeZone, string expectedToday)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero));
        var clock = new BusinessClock(time, Options.Create(new ContractWatchOptions { BusinessTimeZone = timeZone }));

        Assert.Equal(D(expectedToday), clock.Today);
    }

    [Fact]
    public void Today_follows_the_time_provider()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 2, 28, 12, 0, 0, TimeSpan.Zero));
        var clock = new BusinessClock(time, Options.Create(new ContractWatchOptions()));

        time.Advance(TimeSpan.FromDays(1));

        Assert.Equal(D("2026-03-01"), clock.Today);
    }
}
