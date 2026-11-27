using ContractWatch.Domain.Contracts.Events;

namespace ContractWatch.UnitTests.Domain;

public class ContractTermEndTests
{
    [Fact]
    public void Nothing_happens_on_the_end_date_itself()
    {
        var contract = ActiveContract(end: "2026-12-31");

        var outcome = contract.ProcessEndOfTerm(D("2026-12-31"));

        Assert.Equal(TermEndOutcome.NotDue, outcome);
        Assert.Equal(ContractStatus.Active, contract.Status);
        Assert.Empty(contract.DomainEvents);
    }

    [Fact]
    public void Auto_renewing_contract_without_notice_renews_the_day_after_it_ends()
    {
        var contract = ActiveContract(start: "2026-01-01", end: "2026-12-31", terms: RenewalTerms.AutoRenewing(12, 30));

        var outcome = contract.ProcessEndOfTerm(D("2027-01-01"));

        Assert.Equal(TermEndOutcome.Renewed, outcome);
        Assert.Equal(ContractStatus.Active, contract.Status);
        Assert.Equal(D("2027-12-31"), contract.EndDate);
        Assert.Equal(D("2027-12-01"), contract.NoticeDeadline);
        Assert.Equal(1, contract.RenewalCount);
        Assert.Equal(D("2026-01-01"), contract.StartDate);

        var renewal = Assert.Single(contract.Renewals);
        Assert.Equal(1, renewal.RenewalNumber);
        Assert.Equal(D("2026-12-31"), renewal.PreviousEndDate);
        Assert.Equal(D("2027-01-01"), renewal.NewStartDate);
        Assert.Equal(D("2027-12-31"), renewal.NewEndDate);
        Assert.Equal(D("2027-01-01"), renewal.RenewedOn);

        var renewed = Assert.IsType<ContractRenewed>(Assert.Single(contract.DomainEvents));
        Assert.Equal(new ContractRenewed(contract.Id, 1, D("2026-12-31"), D("2027-12-31"), D("2027-12-01"), D("2027-01-01")), renewed);
        Assert.Contains("Renewed", contract.PendingAuditActions);
    }

    [Fact]
    public void Monthly_renewals_keep_month_end_alignment()
    {
        var contract = ActiveContract(start: "2027-01-01", end: "2027-01-31", terms: RenewalTerms.AutoRenewing(1, 7));

        contract.ProcessEndOfTerm(D("2027-02-01"));
        Assert.Equal(D("2027-02-28"), contract.EndDate);
        Assert.Equal(D("2027-02-21"), contract.NoticeDeadline);

        contract.ProcessEndOfTerm(D("2027-03-01"));
        Assert.Equal(D("2027-03-31"), contract.EndDate);
    }

    [Fact]
    public void Annual_renewal_into_a_leap_year_ends_on_the_leap_day()
    {
        var contract = ActiveContract(start: "2026-03-01", end: "2027-02-28", terms: RenewalTerms.AutoRenewing(12, 30));

        contract.ProcessEndOfTerm(D("2027-03-01"));

        Assert.Equal(D("2028-02-29"), contract.EndDate);
        Assert.Equal(D("2028-01-30"), contract.NoticeDeadline);
    }

    [Fact]
    public void Auto_renewing_contract_with_notice_expires_instead_of_renewing()
    {
        var contract = ActiveContract(end: "2026-12-31", terms: RenewalTerms.AutoRenewing(12, 30));
        contract.GiveNotice(D("2026-11-20"), null, D("2026-11-20"));

        var outcome = contract.ProcessEndOfTerm(D("2027-01-01"));

        Assert.Equal(TermEndOutcome.Expired, outcome);
        Assert.Equal(ContractStatus.Expired, contract.Status);
        Assert.Equal(D("2026-12-31"), contract.EndDate);
        Assert.Empty(contract.Renewals);
        var expired = Assert.IsType<ContractExpired>(Assert.Single(contract.DomainEvents));
        Assert.Equal(ExpiryReason.NoticeGiven, expired.Reason);
        Assert.Equal(D("2026-12-31"), expired.EndDate);
    }

    [Fact]
    public void Fixed_term_contract_expires()
    {
        var contract = ActiveContract(end: "2026-12-31", terms: RenewalTerms.FixedTerm(30));

        var outcome = contract.ProcessEndOfTerm(D("2027-01-01"));

        Assert.Equal(TermEndOutcome.Expired, outcome);
        Assert.Equal(ContractStatus.Expired, contract.Status);
        var expired = Assert.IsType<ContractExpired>(Assert.Single(contract.DomainEvents));
        Assert.Equal(ExpiryReason.NotAutoRenewing, expired.Reason);
    }

    [Fact]
    public void Missed_terms_are_caught_up_one_renewal_at_a_time()
    {
        var contract = ActiveContract(start: "2026-01-01", end: "2026-01-31", terms: RenewalTerms.AutoRenewing(1, 7));
        var today = D("2026-04-15");

        var outcomes = new List<TermEndOutcome>();
        while (contract.IsTermEnded(today))
        {
            outcomes.Add(contract.ProcessEndOfTerm(today));
        }

        Assert.Equal(new[] { TermEndOutcome.Renewed, TermEndOutcome.Renewed, TermEndOutcome.Renewed }, outcomes);
        Assert.Equal(D("2026-04-30"), contract.EndDate);
        Assert.Equal(3, contract.RenewalCount);
        Assert.Equal(
            new[] { "2026-02-28", "2026-03-31", "2026-04-30" }.Select(D),
            contract.Renewals.Select(r => r.NewEndDate));
        Assert.Equal(3, contract.DomainEvents.OfType<ContractRenewed>().Count());
    }

    [Theory]
    [InlineData(ContractStatus.Draft)]
    [InlineData(ContractStatus.Expired)]
    [InlineData(ContractStatus.Terminated)]
    public void Only_active_contracts_are_processed_at_end_of_term(ContractStatus status)
    {
        var contract = ContractIn(status);
        contract.ClearDomainEvents();

        var outcome = contract.ProcessEndOfTerm(D("2030-01-01"));

        Assert.Equal(TermEndOutcome.NotDue, outcome);
        Assert.Equal(status, contract.Status);
        Assert.Empty(contract.DomainEvents);
    }
}
