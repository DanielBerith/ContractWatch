using ContractWatch.Application.Common;
using ContractWatch.Application.Contracts;
using ContractWatch.Application.Counterparties;
using ContractWatch.Application.Lifecycle;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ContractWatch.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddOptions<ContractWatchOptions>()
            .BindConfiguration(ContractWatchOptions.SectionName)
            .Validate(
                o => TimeZoneInfo.TryFindSystemTimeZoneById(o.BusinessTimeZone, out _),
                $"{ContractWatchOptions.SectionName}:{nameof(ContractWatchOptions.BusinessTimeZone)} is not a known time zone id.")
            .Validate(
                o => o.NoticeWindowLeadDays is >= 0 and <= 365,
                $"{ContractWatchOptions.SectionName}:{nameof(ContractWatchOptions.NoticeWindowLeadDays)} must be between 0 and 365.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<BusinessClock>();

        services.AddScoped<CounterpartyService>();
        services.AddScoped<ContractService>();
        services.AddScoped<ContractQueries>();
        services.AddScoped<ContractLifecycleProcessor>();

        return services;
    }
}
