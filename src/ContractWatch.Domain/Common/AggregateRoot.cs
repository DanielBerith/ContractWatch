namespace ContractWatch.Domain.Common;

/// <summary>
/// Base class for aggregate roots. Collects domain events and named audit actions until the
/// persistence layer saves the aggregate. Timestamps and the concurrency version are maintained
/// by the persistence layer, never by business code.
/// </summary>
public abstract class AggregateRoot : Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];
    private readonly List<string> _pendingAuditActions = [];

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Optimistic concurrency token, incremented on every save.</summary>
    public int Version { get; private set; }

    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    /// <summary>Business names of the changes made since the last save (for example "Activated").</summary>
    public IReadOnlyList<string> PendingAuditActions => _pendingAuditActions;

    public void ClearDomainEvents() => _domainEvents.Clear();

    public void ClearPendingAuditActions() => _pendingAuditActions.Clear();

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    protected void RecordAuditAction(string action) => _pendingAuditActions.Add(action);
}
