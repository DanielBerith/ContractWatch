using ContractWatch.Domain.Common;

namespace ContractWatch.Domain.Contracts.Events;

/// <summary>
/// An active contract without notice has come within the configured lead time of its notice deadline.
/// Raised once per term.
/// </summary>
public sealed record ContractEnteredNoticeWindow(
    Guid ContractId,
    DateOnly NoticeDeadline,
    DateOnly EndDate,
    bool AutoRenew,
    DateOnly OccurredOn) : IDomainEvent;

/// <summary>An active contract passed its end date and was extended by its renewal length.</summary>
public sealed record ContractRenewed(
    Guid ContractId,
    int RenewalNumber,
    DateOnly PreviousEndDate,
    DateOnly NewEndDate,
    DateOnly NewNoticeDeadline,
    DateOnly OccurredOn) : IDomainEvent;

public enum ExpiryReason
{
    /// <summary>The contract auto-renews but notice was given before the deadline.</summary>
    NoticeGiven,

    /// <summary>The contract does not auto-renew.</summary>
    NotAutoRenewing,
}

/// <summary>An active contract passed its end date and did not renew.</summary>
public sealed record ContractExpired(
    Guid ContractId,
    DateOnly EndDate,
    ExpiryReason Reason,
    DateOnly OccurredOn) : IDomainEvent;
