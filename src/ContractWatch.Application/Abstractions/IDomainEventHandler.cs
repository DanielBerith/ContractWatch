using ContractWatch.Domain.Common;

namespace ContractWatch.Application.Abstractions;

/// <summary>
/// Reacts to a domain event after the change that raised it has been saved. Register
/// implementations in DI (for example, future email or in-app notification senders).
/// </summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}

public interface IDomainEventDispatcher
{
    Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken);
}
