using ContractWatch.Domain.Auditing;
using ContractWatch.Domain.Common;
using ContractWatch.Domain.Contracts.Events;

namespace ContractWatch.Domain.Contracts;

/// <summary>
/// A contract with a counterparty, and the rules for its lifecycle and dates.
/// </summary>
/// <remarks>
/// Methods that depend on the current date take <c>today</c> as a parameter: the domain never
/// reads a clock. Callers obtain "today" from <see cref="TimeProvider"/> in the business time zone.
/// </remarks>
public sealed class Contract : AggregateRoot, IAuditable
{
    public const int TitleMaxLength = 200;
    public const int ReferenceMaxLength = 50;
    public const int DescriptionMaxLength = 2000;
    public const int NoteMaxLength = 1000;

    private readonly List<RenewalHistoryEntry> _renewals = [];

    private Contract()
    {
        Title = string.Empty;
        Owner = null!;
        Value = null!;
        RenewalTerms = null!;
    }

    public string Title { get; private set; }

    /// <summary>Optional human-friendly identifier, such as the counterparty's contract number.</summary>
    public string? Reference { get; private set; }

    public string? Description { get; private set; }

    public Guid CounterpartyId { get; private set; }

    public ContractOwner Owner { get; private set; }

    public DateOnly StartDate { get; private set; }

    /// <summary>The last day of the current term (inclusive). Moves forward on each renewal.</summary>
    public DateOnly EndDate { get; private set; }

    public Money Value { get; private set; }

    public RenewalTerms RenewalTerms { get; private set; }

    /// <summary>
    /// The last day on which notice can be given for the current term. Derived from
    /// <see cref="EndDate"/> and the notice period; stored so it can be queried and indexed.
    /// </summary>
    public DateOnly NoticeDeadline { get; private set; }

    /// <summary>Day of month that renewal terms start on. See <see cref="TermCalendar.AnchorDayFor"/>.</summary>
    public int RenewalAnchorDay { get; private set; }

    public ContractStatus Status { get; private set; }

    public DateOnly? ActivatedOn { get; private set; }

    public DateOnly? NoticeGivenOn { get; private set; }

    public string? NoticeNote { get; private set; }

    /// <summary>When the current term entered its notice window; reset whenever the term changes.</summary>
    public DateOnly? NoticeWindowEnteredOn { get; private set; }

    public DateOnly? TerminatedOn { get; private set; }

    public string? TerminationReason { get; private set; }

    public int RenewalCount { get; private set; }

    public IReadOnlyList<RenewalHistoryEntry> Renewals => _renewals;

    public static Contract Create(ContractDetails details)
    {
        var contract = new Contract
        {
            Id = Guid.CreateVersion7(),
            Status = ContractStatus.Draft,
        };

        contract.Apply(details);
        contract.RecordAuditAction("Created");
        return contract;
    }

    /// <summary>Edits the contract data. Allowed while Draft or Active; status changes have their own methods.</summary>
    public void Update(ContractDetails details)
    {
        if (ContractLifecycle.IsTerminal(Status))
        {
            throw new InvalidContractTransitionException(Status, "edit");
        }

        Apply(details);
        RecordAuditAction("Updated");
    }

    public void Activate(DateOnly today)
    {
        EnsureCanTransitionTo(ContractStatus.Active, "activate");

        if (EndDate < today)
        {
            throw new DomainException(
                ContractErrors.AlreadyEnded,
                $"The contract ended on {EndDate:yyyy-MM-dd}. Update its dates to the current term before activating it.");
        }

        Status = ContractStatus.Active;
        ActivatedOn = today;
        RecordAuditAction("Activated");
    }

    /// <summary>
    /// Records that notice has been given, so the contract expires at the end of the current term
    /// instead of renewing. Notice must be given on or before the notice deadline.
    /// </summary>
    public void GiveNotice(DateOnly givenOn, string? note, DateOnly today)
    {
        if (Status != ContractStatus.Active)
        {
            throw new InvalidContractTransitionException(Status, "give notice on");
        }

        if (NoticeGivenOn is { } alreadyGivenOn)
        {
            throw new DomainException(ContractErrors.NoticeAlreadyGiven, $"Notice was already given on {alreadyGivenOn:yyyy-MM-dd}.");
        }

        if (givenOn > today)
        {
            throw new DomainException(ContractErrors.NoticeDateInFuture, "Notice cannot be recorded with a future date.");
        }

        if (givenOn > NoticeDeadline)
        {
            throw new DomainException(
                ContractErrors.NoticeDeadlinePassed,
                $"The notice deadline for this term was {NoticeDeadline:yyyy-MM-dd}. Notice given on {givenOn:yyyy-MM-dd} is too late; terminate the contract if it must end early.");
        }

        EnsureMaxLength(note, NoteMaxLength, "Notice note");

        NoticeGivenOn = givenOn;
        NoticeNote = Normalize(note);
        RecordAuditAction("NoticeGiven");
    }

    /// <summary>Ends an active contract early. A reason is mandatory.</summary>
    public void Terminate(string reason, DateOnly today)
    {
        EnsureCanTransitionTo(ContractStatus.Terminated, "terminate");

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException(ContractErrors.TerminationReasonRequired, "A reason is required to terminate a contract.");
        }

        EnsureMaxLength(reason, NoteMaxLength, "Termination reason");

        Status = ContractStatus.Terminated;
        TerminatedOn = today;
        TerminationReason = reason.Trim();
        RecordAuditAction("Terminated");
    }

    /// <summary>True when the contract is active and <paramref name="today"/> is after its end date.</summary>
    public bool IsTermEnded(DateOnly today) => Status == ContractStatus.Active && EndDate < today;

    /// <summary>
    /// Handles one ended term: renews it if the contract auto-renews and no notice was given,
    /// otherwise expires it. Call repeatedly while <see cref="IsTermEnded"/> is true to catch up
    /// on several missed terms; each call records exactly one renewal or the expiry.
    /// </summary>
    public TermEndOutcome ProcessEndOfTerm(DateOnly today)
    {
        if (!IsTermEnded(today))
        {
            return TermEndOutcome.NotDue;
        }

        if (RenewalTerms.AutoRenew && NoticeGivenOn is null)
        {
            Renew(today);
            return TermEndOutcome.Renewed;
        }

        Expire(today);
        return TermEndOutcome.Expired;
    }

    /// <summary>
    /// True when the contract is active, notice has not been given, and the notice deadline is
    /// between today and <paramref name="leadDays"/> days from today (inclusive).
    /// </summary>
    public bool IsInNoticeWindow(DateOnly today, int leadDays)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(leadDays);

        return Status == ContractStatus.Active
            && NoticeGivenOn is null
            && NoticeDeadline >= today
            && NoticeDeadline <= today.AddDays(leadDays);
    }

    /// <summary>
    /// Marks the current term as having entered its notice window and raises
    /// <see cref="ContractEnteredNoticeWindow"/>. Does nothing (returns false) if the contract is
    /// not in the window or the event was already raised for this term.
    /// </summary>
    public bool TryEnterNoticeWindow(DateOnly today, int leadDays)
    {
        if (NoticeWindowEnteredOn is not null || !IsInNoticeWindow(today, leadDays))
        {
            return false;
        }

        NoticeWindowEnteredOn = today;
        RecordAuditAction("NoticeWindowEntered");
        Raise(new ContractEnteredNoticeWindow(Id, NoticeDeadline, EndDate, RenewalTerms.AutoRenew, today));
        return true;
    }

    private void Renew(DateOnly today)
    {
        var renewalLength = RenewalTerms.RenewalLengthMonths
            ?? throw new InvalidOperationException("Auto-renewing contracts always have a renewal length.");

        var previousEndDate = EndDate;
        var newEndDate = TermCalendar.NextTermEnd(previousEndDate, renewalLength, RenewalAnchorDay);

        RenewalCount++;
        SetTermEnd(newEndDate);
        _renewals.Add(new RenewalHistoryEntry(Id, RenewalCount, previousEndDate, newEndDate, today));

        RecordAuditAction("Renewed");
        Raise(new ContractRenewed(Id, RenewalCount, previousEndDate, newEndDate, NoticeDeadline, today));
    }

    private void Expire(DateOnly today)
    {
        EnsureCanTransitionTo(ContractStatus.Expired, "expire");

        var reason = RenewalTerms.AutoRenew ? ExpiryReason.NoticeGiven : ExpiryReason.NotAutoRenewing;
        Status = ContractStatus.Expired;

        RecordAuditAction("Expired");
        Raise(new ContractExpired(Id, EndDate, reason, today));
    }

    private void Apply(ContractDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(details.Owner);
        ArgumentNullException.ThrowIfNull(details.Value);
        ArgumentNullException.ThrowIfNull(details.RenewalTerms);

        if (string.IsNullOrWhiteSpace(details.Title))
        {
            throw new DomainException(ContractErrors.TitleRequired, "Contract title is required.");
        }

        EnsureMaxLength(details.Title, TitleMaxLength, "Title");
        EnsureMaxLength(details.Reference, ReferenceMaxLength, "Reference");
        EnsureMaxLength(details.Description, DescriptionMaxLength, "Description");

        if (details.CounterpartyId == Guid.Empty)
        {
            throw new DomainException(ContractErrors.CounterpartyRequired, "A counterparty is required.");
        }

        if (details.EndDate <= details.StartDate)
        {
            throw new DomainException(ContractErrors.EndDateNotAfterStartDate, "End date must be after start date.");
        }

        Title = details.Title.Trim();
        Reference = Normalize(details.Reference);
        Description = Normalize(details.Description);
        CounterpartyId = details.CounterpartyId;
        Owner = details.Owner;
        StartDate = details.StartDate;
        Value = details.Value;
        RenewalTerms = details.RenewalTerms;

        if (details.EndDate != EndDate)
        {
            // A user-entered end date defines the renewal cadence from here on.
            RenewalAnchorDay = TermCalendar.AnchorDayFor(details.EndDate);
        }

        SetTermEnd(details.EndDate);
    }

    private void SetTermEnd(DateOnly endDate)
    {
        var deadline = RenewalTerms.NoticeDeadlineFor(endDate);
        if (deadline != NoticeDeadline || endDate != EndDate)
        {
            // A new term (or a moved deadline) gets its own notice-window event.
            NoticeWindowEnteredOn = null;
        }

        EndDate = endDate;
        NoticeDeadline = deadline;
    }

    private void EnsureCanTransitionTo(ContractStatus target, string action)
    {
        if (!ContractLifecycle.CanTransition(Status, target))
        {
            throw new InvalidContractTransitionException(Status, action);
        }
    }

    private static void EnsureMaxLength(string? value, int maxLength, string fieldName)
    {
        if (value is not null && value.Trim().Length > maxLength)
        {
            throw new DomainException(ContractErrors.FieldTooLong, $"{fieldName} cannot exceed {maxLength} characters.");
        }
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
