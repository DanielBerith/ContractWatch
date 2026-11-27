using System.Collections.Concurrent;
using ContractWatch.Application.Abstractions;
using ContractWatch.Domain.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ContractWatch.Infrastructure.Events;

/// <summary>
/// In-process dispatch to every registered <see cref="IDomainEventHandler{TEvent}"/>, after commit.
/// A failing handler is logged and does not affect the others or the already-saved change.
/// </summary>
/// <remarks>
/// For guaranteed delivery (for example, emails that must not be lost on a crash), replace this
/// with a transactional outbox: write the events in the same transaction and deliver them from a worker.
/// </remarks>
internal sealed class DomainEventDispatcher(IServiceProvider serviceProvider, ILogger<DomainEventDispatcher> logger)
    : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<Type, HandlerInvoker> Invokers = new();

    public async Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken)
    {
        foreach (var domainEvent in domainEvents)
        {
            var invoker = Invokers.GetOrAdd(
                domainEvent.GetType(),
                type => (HandlerInvoker)Activator.CreateInstance(typeof(HandlerInvoker<>).MakeGenericType(type))!);

            await invoker.InvokeAsync(domainEvent, serviceProvider, logger, cancellationToken);
        }
    }

    private abstract class HandlerInvoker
    {
        public abstract Task InvokeAsync(IDomainEvent domainEvent, IServiceProvider services, ILogger logger, CancellationToken cancellationToken);
    }

    private sealed class HandlerInvoker<TEvent> : HandlerInvoker
        where TEvent : IDomainEvent
    {
        public override async Task InvokeAsync(IDomainEvent domainEvent, IServiceProvider services, ILogger logger, CancellationToken cancellationToken)
        {
            foreach (var handler in services.GetServices<IDomainEventHandler<TEvent>>())
            {
                try
                {
                    await handler.HandleAsync((TEvent)domainEvent, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Domain event handler {Handler} failed for {EventType}.", handler.GetType().Name, typeof(TEvent).Name);
                }
            }
        }
    }
}
