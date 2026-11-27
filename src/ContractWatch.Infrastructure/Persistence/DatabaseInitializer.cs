using ContractWatch.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ContractWatch.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public const string SectionName = "ContractWatch:Database";

    /// <summary>Apply pending EF Core migrations at startup.</summary>
    public bool MigrateOnStartup { get; set; } = true;

    /// <summary>Insert demo counterparties and contracts when the database is empty.</summary>
    public bool SeedDemoData { get; set; }
}

public static class DatabaseInitializer
{
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var options = provider.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DatabaseInitializer));
        var db = provider.GetRequiredService<ContractWatchDbContext>();

        logger.LogInformation("Using database {DataSource}.", db.Database.GetDbConnection().DataSource);

        if (options.MigrateOnStartup)
        {
            await db.Database.MigrateAsync(cancellationToken);
        }

        if (options.SeedDemoData)
        {
            await provider.GetRequiredService<DemoDataSeeder>().SeedAsync(cancellationToken);
        }
    }
}
