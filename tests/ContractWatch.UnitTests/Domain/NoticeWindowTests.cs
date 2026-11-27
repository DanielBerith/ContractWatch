using ContractWatch.Domain.Contracts.Events;

namespace ContractWatch.UnitTests.Domain;

public class NoticeWindowTests
{
    private const int LeadDays = 30;

    // End 2026-12-31, 30 days notice -> deadline 2026-12-01 -> window opens 2026-11-01.

    [Theory]
    [InlineData("2026-10-31", false)] // one day before the window opens
    [InlineData("2026-11-01", true)] // window opens: deadline is exactly 30 days away
    [InlineData("2026-12-01", true)] // deadline day
    [InlineData("2026-12-02", false)] // deadline passed: too late for a decision
    public void Window_runs_from_lead_days_before_the_deadline_until_the_deadline(string today, bool inWindow)
    {
        var contract = ActiveContract(end: "2026-12-31", terms: RenewalTerms.AutoRenewing(12, 30));

        Assert.Equal(inWindow, contract.IsInNoticeWindow(D(today), LeadDays));
    }

    [Fact]
    public void Entering_the_window_raises_the_event_once_per_term()
    {
        var contract = ActiveContract(end: "2026-12-31", terms: RenewalTerms.AutoRenewing(12, 30));

        Assert.True(contract.TryEnterNoticeWindow(D("2026-11-01"), LeadDays));
        Assert.False(contract.TryEnterNoticeWindow(D("2026-11-02"), LeadDays));

        var entered = Assert.IsType<ContractEnteredNoticeWindow>(Assert.Single(contract.DomainEvents));
        Assert.Equal(new ContractEnteredNoticeWindow(contract.Id, D("2026-12-01"), D("2026-12-31"), true, D("2026-11-01")), entered);
        Assert.Equal(D("2026-11-01"), contract.NoticeWindowEnteredOn);
    }

    [Fact]
    public void No_event_when_notice_has_already_been_given()
    {
        var contract = ActiveContract(end: "2026-12-31");
        contract.GiveNotice(D("2026-10-01"), null, D("2026-10-01"));

        Assert.False(contract.TryEnterNoticeWindow(D("2026-11-15"), LeadDays));
        Assert.Empty(contract.DomainEvents);
    }

    [Fact]
    public void No_event_for_drafts()
    {
        var contract = DraftContract(end: "2026-12-31");

        Assert.False(contract.TryEnterNoticeWindow(D("2026-11-15"), LeadDays));
    }

    [Fact]
    public void Renewal_starts_a_new_window_for_the_new_term()
    {
        var contract = ActiveContract(end: "2026-12-31", terms: RenewalTerms.AutoRenewing(12, 30));
        contract.TryEnterNoticeWindow(D("2026-11-01"), LeadDays);

        contract.ProcessEndOfTerm(D("2027-01-01"));

        Assert.Null(contract.NoticeWindowEnteredOn);
        Assert.False(contract.TryEnterNoticeWindow(D("2027-01-01"), LeadDays)); // new deadline 2027-12-01 is far away
        Assert.True(contract.TryEnterNoticeWindow(D("2027-11-01"), LeadDays));
        Assert.Equal(2, contract.DomainEvents.OfType<ContractEnteredNoticeWindow>().Count());
    }

    [Fact]
    public void Moving_the_end_date_resets_the_window()
    {
        var contract = ActiveContract(end: "2026-12-31");
        contract.TryEnterNoticeWindow(D("2026-11-01"), LeadDays);

        contract.Update(Details(end: "2027-06-30"));

        Assert.Null(contract.NoticeWindowEnteredOn);
    }
}
