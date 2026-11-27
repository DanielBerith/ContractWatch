using System.Text.Json;
using ContractWatch.Domain.Contracts;

namespace ContractWatch.Application.Contracts;

// ---- Requests ---------------------------------------------------------------------------
// Value-type fields are nullable so a missing field is reported as "required" instead of
// silently defaulting (0, false, 0001-01-01).

public sealed record OwnerInput(string? Name, string? Email);

public sealed record MoneyInput(decimal? Amount, string? Currency);

public sealed record RenewalTermsInput(bool? AutoRenew, int? RenewalLengthMonths, int? NoticePeriodDays);

/// <summary>Body for creating a contract (as Draft) and for editing one.</summary>
public sealed record ContractRequest(
    string? Title,
    string? Reference,
    string? Description,
    Guid? CounterpartyId,
    OwnerInput? Owner,
    DateOnly? StartDate,
    DateOnly? EndDate,
    MoneyInput? Value,
    RenewalTermsInput? RenewalTerms);

/// <summary>Body for giving notice. <c>GivenOn</c> defaults to today.</summary>
public sealed record GiveNoticeRequest(DateOnly? GivenOn, string? Note);

public sealed record TerminateContractRequest(string? Reason);

public enum ContractSortField
{
    EndDate,
    NoticeDeadline,
    Title,
    CreatedAt,
}

/// <param name="Status">Draft, Active, Expired or Terminated (case-insensitive).</param>
/// <param name="SortBy">EndDate (default), NoticeDeadline, Title or CreatedAt (case-insensitive).</param>
public sealed record ContractListQuery(
    string? Status,
    Guid? CounterpartyId,
    string? OwnerEmail,
    bool? AutoRenew,
    DateOnly? EndDateFrom,
    DateOnly? EndDateTo,
    string? Search,
    string? SortBy,
    bool? Descending,
    int? Page,
    int? PageSize);

/// <param name="WithinDays">Window size in days from today (inclusive). Default 30.</param>
/// <param name="IncludeNoticeGiven">Include contracts where notice was already given. Default false: those need no decision.</param>
public sealed record UpcomingNoticeDeadlinesQuery(int? WithinDays, bool? IncludeNoticeGiven, int? Page, int? PageSize);

// ---- Responses --------------------------------------------------------------------------

public sealed record OwnerDto(string Name, string Email);

public sealed record MoneyDto(decimal Amount, string Currency);

public sealed record RenewalTermsDto(bool AutoRenew, int? RenewalLengthMonths, int NoticePeriodDays);

public sealed record RenewalHistoryDto(
    int RenewalNumber,
    DateOnly PreviousEndDate,
    DateOnly NewStartDate,
    DateOnly NewEndDate,
    DateOnly RenewedOn);

public sealed record ContractDto(
    Guid Id,
    string Title,
    string? Reference,
    string? Description,
    Guid CounterpartyId,
    string CounterpartyName,
    OwnerDto Owner,
    DateOnly StartDate,
    DateOnly EndDate,
    MoneyDto Value,
    RenewalTermsDto RenewalTerms,
    ContractStatus Status,
    DateOnly NoticeDeadline,
    int? DaysUntilNoticeDeadline,
    DateOnly? ActivatedOn,
    DateOnly? NoticeGivenOn,
    string? NoticeNote,
    DateOnly? TerminatedOn,
    string? TerminationReason,
    int RenewalCount,
    IReadOnlyList<RenewalHistoryDto> Renewals,
    int Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record ContractSummaryDto(
    Guid Id,
    string Title,
    string? Reference,
    Guid CounterpartyId,
    string CounterpartyName,
    string OwnerName,
    string OwnerEmail,
    ContractStatus Status,
    DateOnly StartDate,
    DateOnly EndDate,
    DateOnly NoticeDeadline,
    bool AutoRenew,
    decimal ValueAmount,
    string ValueCurrency,
    DateOnly? NoticeGivenOn);

public sealed record UpcomingNoticeDeadlineDto(
    Guid ContractId,
    string Title,
    string? Reference,
    Guid CounterpartyId,
    string CounterpartyName,
    string OwnerName,
    string OwnerEmail,
    DateOnly EndDate,
    DateOnly NoticeDeadline,
    int DaysUntilDeadline,
    bool AutoRenew,
    DateOnly? NoticeGivenOn);

public sealed record AuditValueChange(JsonElement? Old, JsonElement? New);

public sealed record AuditEntryDto(
    long Id,
    string Action,
    string Actor,
    DateTimeOffset OccurredAt,
    IReadOnlyDictionary<string, AuditValueChange> Changes);
