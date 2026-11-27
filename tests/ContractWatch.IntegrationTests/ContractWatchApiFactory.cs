using System.Collections.Concurrent;
using ContractWatch.Application.Abstractions;
using ContractWatch.Application.Lifecycle;
using ContractWatch.Domain.Common;
using ContractWatch.Domain.Contracts.Events;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace ContractWatch.IntegrationTests;

/// <summary>
/// Runs the real API in memory against its own temporary SQLite file, with a controllable clock.
/// The hosted daily job is disabled; tests run the lifecycle processor explicitly at chosen dates.
/// </summary>
public sealed class ContractWatchApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"contractwatch-tests-{Guid.NewGuid():N}.db");

    public ContractWatchApiFactory(DateTimeOffset utcNow)
    {
        Clock = new FakeTimeProvider(utcNow);
    }

    public FakeTimeProvider Clock { get; }

    public RecordingEventHandler Events { get; } = new();

    public async Task<LifecycleRunResult> RunLifecycleJobAsync(CancellationToken cancellationToken)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ContractLifecycleProcessor>().RunAsync(cancellationToken);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:ContractWatch"] = $"Data Source={_databasePath}",
            ["ContractWatch:BusinessTimeZone"] = "UTC",
            ["ContractWatch:NoticeWindowLeadDays"] = "30",
            ["ContractWatch:LifecycleJob:Enabled"] = "false",
            ["ContractWatch:Database:MigrateOnStartup"] = "true",
            ["ContractWatch:Database:SeedDemoData"] = "false",
        }));

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);

            services.AddSingleton<IDomainEventHandler<ContractEnteredNoticeWindow>>(Events);
            services.AddSingleton<IDomainEventHandler<ContractRenewed>>(Events);
            services.AddSingleton<IDomainEventHandler<ContractExpired>>(Events);
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            File.Delete(_databasePath + suffix);
        }
    }
}

/// <summary>Captures every dispatched domain event, as a notification handler would receive them.</summary>
public sealed class RecordingEventHandler :
    IDomainEventHandler<ContractEnteredNoticeWindow>,
    IDomainEventHandler<ContractRenewed>,
    IDomainEventHandler<ContractExpired>
{
    private readonly ConcurrentQueue<IDomainEvent> _events = new();

    public IReadOnlyList<IDomainEvent> All => _events.ToList();

    public Task HandleAsync(ContractEnteredNoticeWindow domainEvent, CancellationToken cancellationToken) => Record(domainEvent);

    public Task HandleAsync(ContractRenewed domainEvent, CancellationToken cancellationToken) => Record(domainEvent);

    public Task HandleAsync(ContractExpired domainEvent, CancellationToken cancellationToken) => Record(domainEvent);

    private Task Record(IDomainEvent domainEvent)
    {
        _events.Enqueue(domainEvent);
        return Task.CompletedTask;
    }
}
