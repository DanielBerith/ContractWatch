using ContractWatch.Application.Common;
using ContractWatch.Application.Lifecycle;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ContractWatch.Infrastructure.Jobs;

/// <summary>
/// Hosts <see cref="ContractLifecycleProcessor"/>: once at startup and then daily at the configured
/// local time. Scheduling uses <see cref="TimeProvider"/>, so tests can drive it with a fake clock.
/// </summary>
/// <remarks>
/// Safe to run on several instances at once (optimistic concurrency stops double processing), but
/// with more than one instance a distributed lock would avoid the wasted work.
/// </remarks>
internal sealed class DailyLifecycleJob(
    IServiceScopeFactory scopeFactory,
    BusinessClock clock,
    TimeProvider timeProvider,
    IOptions<LifecycleJobOptions> options,
    ILogger<DailyLifecycleJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Daily contract lifecycle job is disabled.");
            return;
        }

        // Let host startup finish before the first run.
        await Task.Yield();

        if (settings.RunOnStartup)
        {
            await RunOnceAsync(stoppingToken);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = timeProvider.GetUtcNow();
            var nextRun = DailySchedule.NextOccurrence(now, settings.DailyRunTime, clock.TimeZone);
            logger.LogInformation("Next contract lifecycle run at {NextRun:O}.", nextRun);

            try
            {
                await Task.Delay(nextRun - now, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await RunOnceAsync(stoppingToken);
        }
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<ContractLifecycleProcessor>();
            await processor.RunAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
        catch (Exception ex)
        {
            // Never let a failed run stop the host; the next run catches up.
            logger.LogError(ex, "Contract lifecycle run failed.");
        }
    }
}
