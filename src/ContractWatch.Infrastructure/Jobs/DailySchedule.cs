namespace ContractWatch.Infrastructure.Jobs;

public static class DailySchedule
{
    /// <summary>
    /// The next instant strictly after <paramref name="utcNow"/> at which the local clock in
    /// <paramref name="zone"/> shows <paramref name="timeOfDay"/>. If that local time does not exist
    /// on a given day (a daylight-saving gap), the first valid time after it is used.
    /// </summary>
    public static DateTimeOffset NextOccurrence(DateTimeOffset utcNow, TimeOnly timeOfDay, TimeZoneInfo zone)
    {
        var localToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, zone).DateTime);

        for (var dayOffset = 0; dayOffset <= 2; dayOffset++)
        {
            var candidate = ToUtc(localToday.AddDays(dayOffset).ToDateTime(timeOfDay), zone);
            if (candidate > utcNow)
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Could not compute the next daily run time.");
    }

    private static DateTimeOffset ToUtc(DateTime localTime, TimeZoneInfo zone)
    {
        while (zone.IsInvalidTime(localTime))
        {
            localTime = localTime.AddMinutes(15);
        }

        return new DateTimeOffset(localTime, zone.GetUtcOffset(localTime)).ToUniversalTime();
    }
}
