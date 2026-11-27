namespace ContractWatch.Domain.Contracts;

/// <summary>The user-editable data of a contract, used to create and to update it.</summary>
public sealed record ContractDetails(
    string Title,
    string? Reference,
    string? Description,
    Guid CounterpartyId,
    ContractOwner Owner,
    DateOnly StartDate,
    DateOnly EndDate,
    Money Value,
    RenewalTerms RenewalTerms);
