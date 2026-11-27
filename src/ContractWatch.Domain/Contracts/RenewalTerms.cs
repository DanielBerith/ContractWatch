using ContractWatch.Domain.Common;

namespace ContractWatch.Domain.Contracts;

public sealed record RenewalTerms
{
    public const int MaxRenewalLengthMonths = 120;
    public const int MaxNoticePeriodDays = 3650;

    private RenewalTerms()
    {
    }

    public bool AutoRenew { get; private init; }

    /// <summary>Length of each renewal term. Required when <see cref="AutoRenew"/> is true.</summary>
    public int? RenewalLengthMonths { get; private init; }

    public int NoticePeriodDays { get; private init; }

    public static RenewalTerms AutoRenewing(int renewalLengthMonths, int noticePeriodDays) =>
        Create(autoRenew: true, renewalLengthMonths, noticePeriodDays);

    public static RenewalTerms FixedTerm(int noticePeriodDays) =>
        Create(autoRenew: false, renewalLengthMonths: null, noticePeriodDays);

    public static RenewalTerms Create(bool autoRenew, int? renewalLengthMonths, int noticePeriodDays)
    {
        if (autoRenew && renewalLengthMonths is null)
        {
            throw new DomainException(ContractErrors.RenewalLengthRequired, "A renewal length is required for auto-renewing contracts.");
        }

        if (renewalLengthMonths is < 1 or > MaxRenewalLengthMonths)
        {
            throw new DomainException(ContractErrors.InvalidRenewalLength, $"Renewal length must be between 1 and {MaxRenewalLengthMonths} months.");
        }

        if (noticePeriodDays is < 0 or > MaxNoticePeriodDays)
        {
            throw new DomainException(ContractErrors.InvalidNoticePeriod, $"Notice period must be between 0 and {MaxNoticePeriodDays} days.");
        }

        return new RenewalTerms
        {
            AutoRenew = autoRenew,
            RenewalLengthMonths = renewalLengthMonths,
            NoticePeriodDays = noticePeriodDays,
        };
    }

    public DateOnly NoticeDeadlineFor(DateOnly termEndDate) => TermCalendar.NoticeDeadline(termEndDate, NoticePeriodDays);
}
