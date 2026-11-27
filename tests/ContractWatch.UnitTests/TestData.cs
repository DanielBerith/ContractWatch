using System.Globalization;

namespace ContractWatch.UnitTests;

internal static class TestData
{
    public static readonly Guid CounterpartyId = Guid.Parse("0197f000-0000-7000-8000-000000000001");

    public static DateOnly D(string isoDate) => DateOnly.ParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static ContractDetails Details(string start = "2026-01-01", string end = "2026-12-31", RenewalTerms? terms = null) =>
        new(
            "Test contract",
            "REF-1",
            null,
            CounterpartyId,
            ContractOwner.Create("Test Owner", "test.owner@example.com"),
            D(start),
            D(end),
            Money.Of(1_000m, "EUR"),
            terms ?? RenewalTerms.AutoRenewing(12, 30));

    public static Contract DraftContract(string start = "2026-01-01", string end = "2026-12-31", RenewalTerms? terms = null) =>
        Contract.Create(Details(start, end, terms));

    public static Contract ActiveContract(string start = "2026-01-01", string end = "2026-12-31", RenewalTerms? terms = null)
    {
        var contract = DraftContract(start, end, terms);
        contract.Activate(D(start));
        return contract;
    }

    /// <summary>A contract brought to <paramref name="status"/> through its real lifecycle methods.</summary>
    public static Contract ContractIn(ContractStatus status)
    {
        switch (status)
        {
            case ContractStatus.Draft:
                return DraftContract();
            case ContractStatus.Active:
                return ActiveContract();
            case ContractStatus.Expired:
                var expired = ActiveContract(terms: RenewalTerms.FixedTerm(30));
                expired.ProcessEndOfTerm(D("2027-01-01"));
                return expired;
            case ContractStatus.Terminated:
                var terminated = ActiveContract();
                terminated.Terminate("Supplier went out of business.", D("2026-06-01"));
                return terminated;
            default:
                throw new ArgumentOutOfRangeException(nameof(status));
        }
    }
}
