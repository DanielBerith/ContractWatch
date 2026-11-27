using ContractWatch.Domain.Common;

namespace ContractWatch.Domain.Contracts;

public sealed class InvalidContractTransitionException(ContractStatus currentStatus, string action)
    : DomainException(ContractErrors.InvalidTransition, $"Cannot {action} a contract that is {currentStatus}.")
{
    public ContractStatus CurrentStatus { get; } = currentStatus;

    public string Action { get; } = action;
}
