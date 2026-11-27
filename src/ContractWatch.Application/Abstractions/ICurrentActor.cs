namespace ContractWatch.Application.Abstractions;

/// <summary>Who is making the current change, for the audit trail.</summary>
public interface ICurrentActor
{
    /// <summary>A user name once authentication exists; "anonymous" for unauthenticated requests; "system" for background work.</summary>
    string Name { get; }
}
