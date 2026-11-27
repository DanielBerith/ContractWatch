namespace ContractWatch.Domain.Contracts;

/// <summary>The single source of truth for which status transitions are allowed.</summary>
public static class ContractLifecycle
{
    private static readonly Dictionary<ContractStatus, ContractStatus[]> AllowedTransitions = new()
    {
        [ContractStatus.Draft] = [ContractStatus.Active],
        [ContractStatus.Active] = [ContractStatus.Expired, ContractStatus.Terminated],
        [ContractStatus.Expired] = [],
        [ContractStatus.Terminated] = [],
    };

    public static bool CanTransition(ContractStatus from, ContractStatus to) =>
        AllowedTransitions.TryGetValue(from, out var targets) && targets.Contains(to);

    public static bool IsTerminal(ContractStatus status) =>
        AllowedTransitions.TryGetValue(status, out var targets) && targets.Length == 0;
}
