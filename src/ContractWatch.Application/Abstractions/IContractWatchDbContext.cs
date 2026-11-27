using ContractWatch.Domain.Auditing;
using ContractWatch.Domain.Contracts;
using ContractWatch.Domain.Counterparties;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ContractWatch.Application.Abstractions;

/// <summary>
/// The persistence boundary used by application services. Implemented in Infrastructure;
/// saving also writes audit entries and dispatches domain events.
/// </summary>
public interface IContractWatchDbContext
{
    DbSet<Contract> Contracts { get; }

    DbSet<Counterparty> Counterparties { get; }

    DbSet<AuditEntry> AuditEntries { get; }

    ChangeTracker ChangeTracker { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
