using System.Text.Json;
using System.Text.Json.Serialization;
using ContractWatch.Application.Abstractions;
using ContractWatch.Domain.Auditing;
using ContractWatch.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ContractWatch.Infrastructure.Persistence;

/// <summary>
/// Runs inside every save:
/// stamps CreatedAt/UpdatedAt and the concurrency Version on aggregates, and writes one
/// <see cref="AuditEntry"/> per added or changed <see cref="IAuditable"/> aggregate, with the
/// business action names it recorded and an old/new value diff of every changed property.
/// Working from the change tracker guarantees that no change escapes the audit trail, even one
/// made outside a named domain operation.
/// </summary>
public sealed class AuditingSaveChangesInterceptor(TimeProvider timeProvider, ICurrentActor currentActor) : SaveChangesInterceptor
{
    private static readonly HashSet<string> UnauditedProperties =
    [
        nameof(AggregateRoot.CreatedAt),
        nameof(AggregateRoot.UpdatedAt),
        nameof(AggregateRoot.Version),
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context)
        {
            Apply(context);
        }

        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context)
        {
            Apply(context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Apply(DbContext context)
    {
        context.ChangeTracker.DetectChanges();

        var now = timeProvider.GetUtcNow();
        var auditEntries = new List<AuditEntry>();

        var entries = context.ChangeTracker.Entries<AggregateRoot>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified)
            .ToList();

        foreach (var entry in entries)
        {
            if (entry.Entity is IAuditable && CreateAuditEntry(entry, now) is { } auditEntry)
            {
                auditEntries.Add(auditEntry);
            }

            var version = entry.Property(e => e.Version);
            if (entry.State == EntityState.Added)
            {
                entry.Property(e => e.CreatedAt).CurrentValue = now;
                version.CurrentValue = 1;
            }
            else
            {
                version.CurrentValue = version.OriginalValue + 1;
            }

            entry.Property(e => e.UpdatedAt).CurrentValue = now;
        }

        context.Set<AuditEntry>().AddRange(auditEntries);
    }

    private AuditEntry? CreateAuditEntry(EntityEntry<AggregateRoot> entry, DateTimeOffset now)
    {
        var isNew = entry.State == EntityState.Added;
        var changes = CollectChanges(entry, isNew);
        if (!isNew && changes.Count == 0)
        {
            return null;
        }

        var pendingActions = entry.Entity.PendingAuditActions;
        var action = pendingActions.Count > 0
            ? string.Join(", ", pendingActions)
            : isNew ? "Created" : "Updated";

        return new AuditEntry(
            entry.Metadata.ClrType.Name,
            entry.Entity.Id,
            action,
            currentActor.Name,
            now,
            JsonSerializer.Serialize(changes, JsonOptions));
    }

    private static Dictionary<string, ValueChange> CollectChanges(EntityEntry entry, bool isNew)
    {
        var changes = new Dictionary<string, ValueChange>(StringComparer.Ordinal);

        foreach (var property in entry.Properties)
        {
            if (property.Metadata.IsPrimaryKey() || UnauditedProperties.Contains(property.Metadata.Name))
            {
                continue;
            }

            AddIfChanged(changes, Camel(property.Metadata.Name), property, isNew);
        }

        foreach (var complexProperty in entry.ComplexProperties)
        {
            var prefix = Camel(complexProperty.Metadata.Name);
            foreach (var property in complexProperty.Properties)
            {
                AddIfChanged(changes, $"{prefix}.{Camel(property.Metadata.Name)}", property, isNew);
            }
        }

        return changes;
    }

    private static void AddIfChanged(Dictionary<string, ValueChange> changes, string key, PropertyEntry property, bool isNew)
    {
        if (isNew)
        {
            if (property.CurrentValue is not null)
            {
                changes[key] = new ValueChange(null, property.CurrentValue);
            }
        }
        else if (property.IsModified && !Equals(property.OriginalValue, property.CurrentValue))
        {
            changes[key] = new ValueChange(property.OriginalValue, property.CurrentValue);
        }
    }

    private static string Camel(string name) => JsonNamingPolicy.CamelCase.ConvertName(name);

    private sealed record ValueChange(object? Old, object? New);
}
