using Microsoft.Extensions.Options;

namespace ContractWatch.Application.Common;

/// <summary>
/// Answers "what is today?" for contract rules: the current instant from <see cref="TimeProvider"/>,
/// expressed as a calendar date in the configured business time zone.
/// </summary>
public sealed class BusinessClock
{
    private readonly TimeProvider _timeProvider;

    public BusinessClock(TimeProvider timeProvider, IOptions<ContractWatchOptions> options)
    {
        _timeProvider = timeProvider;
        TimeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.BusinessTimeZone);
    }

    public TimeZoneInfo TimeZone { get; }

    public DateTimeOffset UtcNow => _timeProvider.GetUtcNow();

    public DateTimeOffset LocalNow => TimeZoneInfo.ConvertTime(UtcNow, TimeZone);

    public DateOnly Today => DateOnly.FromDateTime(LocalNow.DateTime);
}
