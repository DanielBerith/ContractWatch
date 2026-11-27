using ContractWatch.Domain.Common;

namespace ContractWatch.UnitTests.Domain;

public class ContractStatusTransitionTests
{
    private static readonly HashSet<(ContractStatus From, ContractStatus To)> Allowed =
    [
        (ContractStatus.Draft, ContractStatus.Active),
        (ContractStatus.Active, ContractStatus.Expired),
        (ContractStatus.Active, ContractStatus.Terminated),
    ];

    public static TheoryData<ContractStatus, ContractStatus> AllPairs()
    {
        var data = new TheoryData<ContractStatus, ContractStatus>();
        foreach (var from in Enum.GetValues<ContractStatus>())
        {
            foreach (var to in Enum.GetValues<ContractStatus>())
            {
                data.Add(from, to);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllPairs))]
    public void Only_documented_transitions_are_allowed(ContractStatus from, ContractStatus to)
    {
        Assert.Equal(Allowed.Contains((from, to)), ContractLifecycle.CanTransition(from, to));
    }

    [Theory]
    [InlineData(ContractStatus.Draft, false)]
    [InlineData(ContractStatus.Active, false)]
    [InlineData(ContractStatus.Expired, true)]
    [InlineData(ContractStatus.Terminated, true)]
    public void Expired_and_terminated_are_terminal(ContractStatus status, bool terminal)
    {
        Assert.Equal(terminal, ContractLifecycle.IsTerminal(status));
    }

    // ---- Activate ----

    [Fact]
    public void Activating_a_draft_makes_it_active()
    {
        var contract = DraftContract();

        contract.Activate(D("2026-01-01"));

        Assert.Equal(ContractStatus.Active, contract.Status);
        Assert.Equal(D("2026-01-01"), contract.ActivatedOn);
        Assert.Contains("Activated", contract.PendingAuditActions);
    }

    [Theory]
    [InlineData(ContractStatus.Active)]
    [InlineData(ContractStatus.Expired)]
    [InlineData(ContractStatus.Terminated)]
    public void Only_drafts_can_be_activated(ContractStatus status)
    {
        var contract = ContractIn(status);

        var ex = Assert.Throws<InvalidContractTransitionException>(() => contract.Activate(D("2026-02-01")));

        Assert.Equal(status, ex.CurrentStatus);
        Assert.Equal(status, contract.Status);
    }

    [Fact]
    public void A_draft_whose_end_date_has_passed_cannot_be_activated()
    {
        var contract = DraftContract(end: "2026-12-31");

        var ex = Assert.Throws<DomainException>(() => contract.Activate(D("2027-01-01")));

        Assert.Equal(ContractErrors.AlreadyEnded, ex.Code);
        Assert.Equal(ContractStatus.Draft, contract.Status);
    }

    [Fact]
    public void A_draft_can_be_activated_on_its_end_date()
    {
        var contract = DraftContract(end: "2026-12-31");

        contract.Activate(D("2026-12-31"));

        Assert.Equal(ContractStatus.Active, contract.Status);
    }

    // ---- Give notice ----

    [Fact]
    public void Giving_notice_records_the_date_and_note_and_keeps_the_contract_active()
    {
        var contract = ActiveContract(end: "2026-12-31"); // deadline 2026-12-01

        contract.GiveNotice(D("2026-10-15"), "  Emailed the account manager.  ", D("2026-10-16"));

        Assert.Equal(ContractStatus.Active, contract.Status);
        Assert.Equal(D("2026-10-15"), contract.NoticeGivenOn);
        Assert.Equal("Emailed the account manager.", contract.NoticeNote);
    }

    [Fact]
    public void Notice_can_be_given_on_the_deadline_day()
    {
        var contract = ActiveContract(end: "2026-12-31");

        contract.GiveNotice(D("2026-12-01"), null, D("2026-12-01"));

        Assert.Equal(D("2026-12-01"), contract.NoticeGivenOn);
    }

    [Fact]
    public void Notice_after_the_deadline_is_rejected()
    {
        var contract = ActiveContract(end: "2026-12-31");

        var ex = Assert.Throws<DomainException>(() => contract.GiveNotice(D("2026-12-02"), null, D("2026-12-02")));

        Assert.Equal(ContractErrors.NoticeDeadlinePassed, ex.Code);
        Assert.Null(contract.NoticeGivenOn);
    }

    [Fact]
    public void Notice_cannot_be_dated_in_the_future()
    {
        var contract = ActiveContract();

        var ex = Assert.Throws<DomainException>(() => contract.GiveNotice(D("2026-06-02"), null, D("2026-06-01")));

        Assert.Equal(ContractErrors.NoticeDateInFuture, ex.Code);
    }

    [Fact]
    public void Notice_cannot_be_given_twice()
    {
        var contract = ActiveContract();
        contract.GiveNotice(D("2026-06-01"), null, D("2026-06-01"));

        var ex = Assert.Throws<DomainException>(() => contract.GiveNotice(D("2026-06-02"), null, D("2026-06-02")));

        Assert.Equal(ContractErrors.NoticeAlreadyGiven, ex.Code);
        Assert.Equal(D("2026-06-01"), contract.NoticeGivenOn);
    }

    [Theory]
    [InlineData(ContractStatus.Draft)]
    [InlineData(ContractStatus.Expired)]
    [InlineData(ContractStatus.Terminated)]
    public void Notice_can_only_be_given_on_active_contracts(ContractStatus status)
    {
        var contract = ContractIn(status);

        var ex = Assert.Throws<InvalidContractTransitionException>(() => contract.GiveNotice(D("2026-06-01"), null, D("2026-06-01")));

        Assert.Equal(status, ex.CurrentStatus);
    }

    // ---- Terminate ----

    [Fact]
    public void Terminating_an_active_contract_records_the_reason_and_date()
    {
        var contract = ActiveContract();

        contract.Terminate("  Breach of SLA.  ", D("2026-05-20"));

        Assert.Equal(ContractStatus.Terminated, contract.Status);
        Assert.Equal(D("2026-05-20"), contract.TerminatedOn);
        Assert.Equal("Breach of SLA.", contract.TerminationReason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Terminating_requires_a_reason(string reason)
    {
        var contract = ActiveContract();

        var ex = Assert.Throws<DomainException>(() => contract.Terminate(reason, D("2026-05-20")));

        Assert.Equal(ContractErrors.TerminationReasonRequired, ex.Code);
        Assert.Equal(ContractStatus.Active, contract.Status);
    }

    [Theory]
    [InlineData(ContractStatus.Draft)]
    [InlineData(ContractStatus.Expired)]
    [InlineData(ContractStatus.Terminated)]
    public void Only_active_contracts_can_be_terminated(ContractStatus status)
    {
        var contract = ContractIn(status);

        var ex = Assert.Throws<InvalidContractTransitionException>(() => contract.Terminate("Reason", D("2026-05-20")));

        Assert.Equal(status, ex.CurrentStatus);
        Assert.Equal(status, contract.Status);
    }

    // ---- Edit ----

    [Theory]
    [InlineData(ContractStatus.Expired)]
    [InlineData(ContractStatus.Terminated)]
    public void Terminal_contracts_cannot_be_edited(ContractStatus status)
    {
        var contract = ContractIn(status);

        Assert.Throws<InvalidContractTransitionException>(() => contract.Update(Details()));
    }

    [Theory]
    [InlineData(ContractStatus.Draft)]
    [InlineData(ContractStatus.Active)]
    public void Draft_and_active_contracts_can_be_edited(ContractStatus status)
    {
        var contract = ContractIn(status);

        contract.Update(Details(end: "2027-03-31", terms: RenewalTerms.AutoRenewing(12, 60)));

        Assert.Equal(D("2027-03-31"), contract.EndDate);
        Assert.Equal(D("2027-01-30"), contract.NoticeDeadline);
        Assert.Equal(1, contract.RenewalAnchorDay);
        Assert.Equal(status, contract.Status);
    }

    [Fact]
    public void End_date_must_be_after_start_date()
    {
        var ex = Assert.Throws<DomainException>(() => DraftContract(start: "2026-05-01", end: "2026-05-01"));

        Assert.Equal(ContractErrors.EndDateNotAfterStartDate, ex.Code);
    }
}
