using ContractWatch.Application.Abstractions;
using ContractWatch.Application.Common;
using ContractWatch.Domain.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ContractWatch.Application.Lifecycle;

public sealed record LifecycleRunResult(
    DateOnly BusinessDate,
    int Renewed,
    int Expired,
    int NoticeWindowsEntered,
    int Failed);

/// <summary>
/// The daily date work. Idempotent: running it twice on the same day changes nothing the second time,
/// and after downtime it catches up (a contract that missed several terms is renewed once per term).
/// </summary>
public sealed class ContractLifecycleProcessor(
    IContractWatchDbContext db,
    BusinessClock clock,
    IOptions<ContractWatchOptions> options,
    ILogger<ContractLifecycleProcessor> logger)
{
    public async Task<LifecycleRunResult> RunAsync(CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var (renewed, expired, endOfTermFailures) = await ProcessEndedTermsAsync(today, cancellationToken);
        var (windowsEntered, noticeWindowFailures) = await ProcessNoticeWindowsAsync(today, cancellationToken);

        var result = new LifecycleRunResult(today, renewed, expired, windowsEntered, endOfTermFailures + noticeWindowFailures);
        logger.LogInformation(
            "Contract lifecycle run for {BusinessDate}: {Renewed} renewed, {Expired} expired, {NoticeWindowsEntered} entered notice window, {Failed} failed.",
            result.BusinessDate, result.Renewed, result.Expired, result.NoticeWindowsEntered, result.Failed);

        return result;
    }

    /// <summary>Active contracts past their end date: renew (one save per term) or expire.</summary>
    private async Task<(int Renewed, int Expired, int Failed)> ProcessEndedTermsAsync(DateOnly today, CancellationToken cancellationToken)
    {
        int renewed = 0, expired = 0, failed = 0;

        var dueIds = await db.Contracts
            .Where(c => c.Status == ContractStatus.Active && c.EndDate < today)
            .OrderBy(c => c.EndDate)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        foreach (var id in dueIds)
        {
            try
            {
                var contract = await db.Contracts.SingleAsync(c => c.Id == id, cancellationToken);
                while (contract.IsTermEnded(today))
                {
                    var outcome = contract.ProcessEndOfTerm(today);
                    await db.SaveChangesAsync(cancellationToken);

                    if (outcome == TermEndOutcome.Renewed)
                    {
                        renewed++;
                    }
                    else if (outcome == TermEndOutcome.Expired)
                    {
                        expired++;
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One bad or concurrently modified contract must not block the rest; it is retried next run.
                failed++;
                logger.LogError(ex, "Failed to process the end of term for contract {ContractId}.", id);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }

        return (renewed, expired, failed);
    }

    /// <summary>Active contracts without notice whose deadline has come within the lead time.</summary>
    private async Task<(int Entered, int Failed)> ProcessNoticeWindowsAsync(DateOnly today, CancellationToken cancellationToken)
    {
        int entered = 0, failed = 0;
        var leadDays = options.Value.NoticeWindowLeadDays;
        var windowEnd = today.AddDays(leadDays);

        var candidateIds = await db.Contracts
            .Where(c => c.Status == ContractStatus.Active
                && c.NoticeGivenOn == null
                && c.NoticeWindowEnteredOn == null
                && c.NoticeDeadline >= today
                && c.NoticeDeadline <= windowEnd)
            .OrderBy(c => c.NoticeDeadline)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

        foreach (var id in candidateIds)
        {
            try
            {
                var contract = await db.Contracts.SingleAsync(c => c.Id == id, cancellationToken);
                if (contract.TryEnterNoticeWindow(today, leadDays))
                {
                    await db.SaveChangesAsync(cancellationToken);
                    entered++;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++;
                logger.LogError(ex, "Failed to open the notice window for contract {ContractId}.", id);
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }

        return (entered, failed);
    }
}
