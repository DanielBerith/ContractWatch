using ContractWatch.Application.Abstractions;
using ContractWatch.Domain.Contracts.Events;
using ContractWatch.Infrastructure.Events;
using ContractWatch.Infrastructure.Jobs;
using ContractWatch.Infrastructure.Persistence;
using ContractWatch.Infrastructure.Persistence.Seeding;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace ContractWatch.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "ContractWatch";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddOptions<DatabaseOptions>().BindConfiguration(DatabaseOptions.SectionName);
        services.AddOptions<LifecycleJobOptions>().BindConfiguration(LifecycleJobOptions.SectionName);

        // The API replaces this with an HttpContext-aware actor; background work stays "system".
        services.TryAddSingleton<ICurrentActor, SystemActor>();

        services.AddSingleton<AuditingSaveChangesInterceptor>();
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();

        // Configuration is read when the context is first resolved (not at registration),
        // so hosts and tests can override the connection string at any point before startup.
        services.AddDbContext<ContractWatchDbContext>((provider, options) =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var environment = provider.GetRequiredService<IHostEnvironment>();
            var connectionString = configuration.GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

            options.UseSqlite(ResolveSqlitePath(connectionString, environment.ContentRootPath));
            options.AddInterceptors(provider.GetRequiredService<AuditingSaveChangesInterceptor>());
        });
        services.AddScoped<IContractWatchDbContext>(provider => provider.GetRequiredService<ContractWatchDbContext>());

        services.AddScoped<DemoDataSeeder>();

        services.AddScoped<IDomainEventHandler<ContractEnteredNoticeWindow>, LoggingDomainEventHandler>();
        services.AddScoped<IDomainEventHandler<ContractRenewed>, LoggingDomainEventHandler>();
        services.AddScoped<IDomainEventHandler<ContractExpired>, LoggingDomainEventHandler>();

        services.AddHostedService<DailyLifecycleJob>();

        return services;
    }

    /// <summary>Anchors a relative SQLite file path to the content root instead of the process working directory.</summary>
    private static string ResolveSqlitePath(string connectionString, string contentRoot)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        var dataSource = builder.DataSource;

        if (!string.IsNullOrEmpty(dataSource)
            && dataSource != ":memory:"
            && !dataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
            && !Path.IsPathRooted(dataSource))
        {
            builder.DataSource = Path.GetFullPath(Path.Combine(contentRoot, dataSource));
        }

        return builder.ToString();
    }

    private sealed class SystemActor : ICurrentActor
    {
        public string Name => "system";
    }
}
