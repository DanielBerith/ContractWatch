using ContractWatch.Application.Abstractions;
using ContractWatch.Domain.Contracts.Events;
using Microsoft.Extensions.Logging;

namespace ContractWatch.Infrastructure.Events;

/// <summary>
/// Placeholder subscriber so events are visible in the logs. Notification handlers
/// (email, in-app) will be registered alongside it as separate features.
/// </summary>
internal sealed class LoggingDomainEventHandler(ILogger<LoggingDomainEventHandler> logger) :
    IDomainEventHandler<ContractEnteredNoticeWindow>,
    IDomainEventHandler<ContractRenewed>,
    IDomainEventHandler<ContractExpired>
{
    public Task HandleAsync(ContractEnteredNoticeWindow e, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Contract {ContractId} entered its notice window: notice deadline {NoticeDeadline}, term ends {EndDate}, auto-renew {AutoRenew}.",
            e.ContractId, e.NoticeDeadline, e.EndDate, e.AutoRenew);
        return Task.CompletedTask;
    }

    public Task HandleAsync(ContractRenewed e, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Contract {ContractId} renewed (#{RenewalNumber}): {PreviousEndDate} -> {NewEndDate}, next notice deadline {NoticeDeadline}.",
            e.ContractId, e.RenewalNumber, e.PreviousEndDate, e.NewEndDate, e.NewNoticeDeadline);
        return Task.CompletedTask;
    }

    public Task HandleAsync(ContractExpired e, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Contract {ContractId} expired after {EndDate} ({Reason}).",
            e.ContractId, e.EndDate, e.Reason);
        return Task.CompletedTask;
    }
}
