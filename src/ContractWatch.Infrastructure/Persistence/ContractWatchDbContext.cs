using ContractWatch.Application.Abstractions;
using ContractWatch.Domain.Auditing;
using ContractWatch.Domain.Common;
using ContractWatch.Domain.Contracts;
using ContractWatch.Domain.Counterparties;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ContractWatch.Infrastructure.Persistence;

public sealed class ContractWatchDbContext(
    DbContextOptions<ContractWatchDbContext> options,
    IDomainEventDispatcher domainEventDispatcher)
    : DbContext(options), IContractWatchDbContext
{
    public DbSet<Contract> Contracts => Set<Contract>();

    public DbSet<Counterparty> Counterparties => Set<Counterparty>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    /// <summary>
    /// Saves, then dispatches the domain events raised by the saved aggregates. Events are only
    /// dispatched after a successful commit, so handlers never see changes that were rolled back.
    /// Audit entries, timestamps and versions are written by <see cref="AuditingSaveChangesInterceptor"/>
    /// inside the same transaction.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var aggregates = ChangeTracker.Entries<AggregateRoot>()
            .Select(e => e.Entity)
            .Where(a => a.DomainEvents.Count > 0 || a.PendingAuditActions.Count > 0)
            .ToList();

        var domainEvents = aggregates.SelectMany(a => a.DomainEvents).ToList();

        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        foreach (var aggregate in aggregates)
        {
            aggregate.ClearDomainEvents();
            aggregate.ClearPendingAuditActions();
        }

        if (domainEvents.Count > 0)
        {
            await domainEventDispatcher.DispatchAsync(domainEvents, cancellationToken);
        }

        return result;
    }

    /// <summary>Synchronous saves would skip async event dispatch, so they are not supported.</summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new NotSupportedException("Use SaveChangesAsync so that domain events are dispatched.");

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ContractWatchDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite cannot compare or order DateTimeOffset columns. Store instants as UTC DateTime,
        // which SQLite keeps as sortable ISO-8601 text.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
    }

    private sealed class UtcDateTimeOffsetConverter() : ValueConverter<DateTimeOffset, DateTime>(
        value => value.UtcDateTime,
        value => new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)));
}
