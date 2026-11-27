namespace ContractWatch.Application.Counterparties;

public sealed record CounterpartyRequest(string? Name, string? ContactName, string? ContactEmail);

public sealed record CounterpartyListQuery(string? Search, int? Page, int? PageSize);

public sealed record CounterpartyDto(
    Guid Id,
    string Name,
    string? ContactName,
    string? ContactEmail,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
