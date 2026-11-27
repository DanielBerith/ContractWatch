namespace ContractWatch.Domain.Auditing;

/// <summary>Marks an aggregate whose every persisted change must produce an <see cref="AuditEntry"/>.</summary>
public interface IAuditable;
