using ContractWatch.Domain.Common;

namespace ContractWatch.Domain.Contracts;

public sealed record Money
{
    private Money()
    {
    }

    public decimal Amount { get; private init; }

    /// <summary>ISO 4217 alphabetic code, upper case.</summary>
    public string Currency { get; private init; } = string.Empty;

    public static Money Of(decimal amount, string currency)
    {
        if (amount < 0)
        {
            throw new DomainException(ContractErrors.InvalidValue, "Contract value cannot be negative.");
        }

        var code = currency?.Trim() ?? string.Empty;
        if (code.Length != 3 || !code.All(char.IsAsciiLetter))
        {
            throw new DomainException(ContractErrors.InvalidCurrency, "Currency must be a three-letter ISO 4217 code.");
        }

        return new Money { Amount = amount, Currency = code.ToUpperInvariant() };
    }

    public override string ToString() => $"{Amount:0.00} {Currency}";
}
