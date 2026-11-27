using ContractWatch.Application.Common;
using ContractWatch.Domain.Contracts;
using ContractWatch.Domain.Counterparties;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ContractWatch.Infrastructure.Persistence.Seeding;

/// <summary>
/// Demo data covering each lifecycle case. Dates are relative to today, so the dataset is always
/// meaningful: two contracts are already past their end date and are renewed or expired by the
/// lifecycle job on its first run. All names and addresses are placeholders on reserved
/// example domains.
/// </summary>
public sealed class DemoDataSeeder(ContractWatchDbContext db, BusinessClock clock, ILogger<DemoDataSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (await db.Counterparties.AnyAsync(cancellationToken))
        {
            logger.LogInformation("Database already has data; skipping demo seed.");
            return;
        }

        var today = clock.Today;

        var hostingVendor = Counterparty.Create("Example Cloud Hosting", "Account Manager", "accounts@hosting.example");
        var facilitiesVendor = Counterparty.Create("Example Facilities Services", "Contracts Desk", "contracts@facilities.example");
        var softwareVendor = Counterparty.Create("Example Software Vendor", "Renewals Team", "renewals@software.example");
        var telecomVendor = Counterparty.Create("Example Telecom", null, "business@telecom.example");
        db.Counterparties.AddRange(hostingVendor, facilitiesVendor, softwareVendor, telecomVendor);

        var itManager = ContractOwner.Create("IT Manager", "it.manager@example.com");
        var facilitiesManager = ContractOwner.Create("Facilities Manager", "facilities.manager@example.com");
        var financeManager = ContractOwner.Create("Finance Manager", "finance.manager@example.com");

        // Auto-renewing, mid-term: notice deadline about 90 days away.
        var hosting = Annual("Cloud hosting platform", "HOST-0001", hostingVendor, itManager, today.AddDays(150),
            Money.Of(48_000m, "EUR"), RenewalTerms.AutoRenewing(12, 60),
            "Auto-renews yearly; 60 days notice. Deadline about 90 days away.");
        hosting.Activate(hosting.StartDate);

        // Fixed term: expires at its end date whatever happens.
        var cleaning = Annual("Office cleaning services", "FAC-0001", facilitiesVendor, facilitiesManager, today.AddDays(120),
            Money.Of(18_500m, "GBP"), RenewalTerms.FixedTerm(30),
            "Fixed term, does not renew. Will expire at its end date.");
        cleaning.Activate(cleaning.StartDate);

        // Notice already given: will expire instead of renewing.
        var crm = Annual("CRM licences", "SW-CRM-01", softwareVendor, financeManager, today.AddDays(45),
            Money.Of(12_000m, "USD"), RenewalTerms.AutoRenewing(12, 30),
            "Auto-renews, but notice was given. Will expire at its end date.");
        crm.Activate(crm.StartDate);
        crm.GiveNotice(today.AddDays(-3), "Moving to an in-house CRM. Notice emailed to the renewals team.", today);

        // About to hit its notice deadline (10 days): appears in upcoming deadlines.
        var mobile = Contract.Create(new ContractDetails(
            "Mobile phone fleet", "TEL-MOB-01", "Auto-renews for 24 months; notice deadline in 10 days.",
            telecomVendor.Id, itManager, today.AddDays(40).AddMonths(-24).AddDays(1), today.AddDays(40),
            Money.Of(31_200m, "EUR"), RenewalTerms.AutoRenewing(24, 30)));
        mobile.Activate(mobile.StartDate);

        // Ended yesterday, auto-renews, no notice: the first job run renews it.
        var analytics = Annual("Website analytics subscription", "SW-AN-01", softwareVendor, facilitiesManager, today.AddDays(-1),
            Money.Of(2_400m, "USD"), RenewalTerms.AutoRenewing(12, 30),
            "Ended yesterday with no notice. The lifecycle job renews it on its first run.");
        analytics.Activate(analytics.StartDate);

        // Ended two days ago, fixed term: the first job run expires it.
        var venue = Annual("Event venue booking", "FAC-EV-01", facilitiesVendor, financeManager, today.AddDays(-2),
            Money.Of(6_750m, "EUR"), RenewalTerms.FixedTerm(14),
            "Fixed term that ended two days ago. The lifecycle job expires it on its first run.");
        venue.Activate(venue.StartDate);

        // Monthly rolling contract ending on a month end: renewals stay on month ends.
        var startOfMonth = new DateOnly(today.Year, today.Month, 1);
        var backup = Contract.Create(new ContractDetails(
            "Backup storage", "HOST-BK-01", "Rolls monthly, month end to month end; 7 days notice.",
            hostingVendor.Id, facilitiesManager, startOfMonth.AddMonths(-5), startOfMonth.AddMonths(1).AddDays(-1),
            Money.Of(350m, "EUR"), RenewalTerms.AutoRenewing(1, 7)));
        backup.Activate(backup.StartDate);

        // Draft: not yet in force, so no date rules apply.
        var fibre = Contract.Create(new ContractDetails(
            "Fibre line upgrade", null, "Draft under negotiation.",
            telecomVendor.Id, financeManager, today.AddDays(30), today.AddDays(30).AddMonths(24).AddDays(-1),
            Money.Of(9_600m, "EUR"), RenewalTerms.AutoRenewing(12, 90)));

        // Terminated early with a reason.
        var legacy = Annual("Legacy on-premise support", "SW-SUP-01", softwareVendor, itManager, today.AddDays(200),
            Money.Of(15_000m, "EUR"), RenewalTerms.AutoRenewing(12, 90),
            "Terminated early.");
        legacy.Activate(legacy.StartDate);
        legacy.Terminate("Platform decommissioned; supplier agreed to an early exit without penalty.", today.AddDays(-20));

        db.Contracts.AddRange(hosting, cleaning, crm, mobile, analytics, venue, backup, fibre, legacy);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Seeded 4 demo counterparties and 9 demo contracts relative to {Today}.", today);
    }

    /// <summary>A 12-month contract ending on <paramref name="endDate"/>.</summary>
    private static Contract Annual(
        string title, string reference, Counterparty counterparty, ContractOwner owner, DateOnly endDate,
        Money value, RenewalTerms terms, string description) =>
        Contract.Create(new ContractDetails(
            title, reference, description, counterparty.Id, owner,
            endDate.AddMonths(-12).AddDays(1), endDate, value, terms));
}
