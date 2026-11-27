namespace ContractWatch.Domain.Auditing;

/// <summary>An immutable record of one saved change to an auditable aggregate.</summary>
public sealed class AuditEntry
{
    private AuditEntry()
    {
        EntityType = Action = Actor = Changes = string.Empty;
    }

    public AuditEntry(string entityType, Guid entityId, string action, string actor, DateTimeOffset occurredAt, string changes)
    {
        EntityType = entityType;
        EntityId = entityId;
        Action = action;
        Actor = actor;
        OccurredAt = occurredAt;
        Changes = changes;
    }

    /// <summary>Database-generated, monotonically increasing; gives a stable order even for identical timestamps.</summary>
    public long Id { get; private set; }

    public string EntityType { get; private set; }

    public Guid EntityId { get; private set; }

    public string Action { get; private set; }

    public string Actor { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    /// <summary>JSON object of changed properties: <c>{"Status":{"old":"Draft","new":"Active"}}</c>.</summary>
    public string Changes { get; private set; }
}
