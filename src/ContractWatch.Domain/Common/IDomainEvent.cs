namespace ContractWatch.Domain.Common;

/// <summary>
/// Something that happened in the domain that other parts of the system may react to
/// (notifications, integrations). Events are dispatched only after the change is saved.
/// </summary>
public interface IDomainEvent
{
    /// <summary>The business date on which the event occurred.</summary>
    DateOnly OccurredOn { get; }
}
