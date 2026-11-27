namespace ContractWatch.Domain.Contracts;

/// <summary>Stable error codes for contract rule violations.</summary>
public static class ContractErrors
{
    public const string InvalidTransition = "contract.invalid_transition";
    public const string TitleRequired = "contract.title_required";
    public const string FieldTooLong = "contract.field_too_long";
    public const string CounterpartyRequired = "contract.counterparty_required";
    public const string EndDateNotAfterStartDate = "contract.end_date_not_after_start_date";
    public const string AlreadyEnded = "contract.already_ended";
    public const string NoticeAlreadyGiven = "contract.notice_already_given";
    public const string NoticeDateInFuture = "contract.notice_date_in_future";
    public const string NoticeDeadlinePassed = "contract.notice_deadline_passed";
    public const string TerminationReasonRequired = "contract.termination_reason_required";
    public const string InvalidOwner = "contract.invalid_owner";
    public const string InvalidValue = "contract.invalid_value";
    public const string InvalidCurrency = "contract.invalid_currency";
    public const string RenewalLengthRequired = "contract.renewal_length_required";
    public const string InvalidRenewalLength = "contract.invalid_renewal_length";
    public const string InvalidNoticePeriod = "contract.invalid_notice_period";
}
