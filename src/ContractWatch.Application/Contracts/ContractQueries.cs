using System.Text.Json;
using ContractWatch.Application.Abstractions;
using ContractWatch.Application.Common;
using ContractWatch.Domain.Contracts;
using Microsoft.EntityFrameworkCore;

namespace ContractWatch.Application.Contracts;

/// <summary>Read-side queries for contracts. Never modifies data.</summary>
public sealed class ContractQueries(IContractWatchDbContext db, BusinessClock clock)
{
    public const int DefaultDeadlineWindowDays = 30;
    public const int MaxDeadlineWindowDays = 366;

    private static readonly JsonSerializerOptions AuditJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ContractDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var contract = await db.Contracts
            .AsNoTracking()
            .Include(c => c.Renewals)
            .SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException("Contract", id);

        var counterpartyName = await db.Counterparties
            .Where(cp => cp.Id == contract.CounterpartyId)
            .Select(cp => cp.Name)
            .SingleAsync(cancellationToken);

        return ToDto(contract, counterpartyName, clock.Today);
    }

    public async Task<PagedResult<ContractSummaryDto>> ListAsync(ContractListQuery query, CancellationToken cancellationToken)
    {
        var errors = new ValidationErrors();
        var (page, pageSize) = Paging.Validate(query.Page, query.PageSize, errors);
        var statusFilter = errors.OptionalEnum<ContractStatus>("status", query.Status);
        var sortBy = errors.OptionalEnum<ContractSortField>("sortBy", query.SortBy) ?? ContractSortField.EndDate;
        if (query.EndDateFrom is { } from && query.EndDateTo is { } to && to < from)
        {
            errors.Add("endDateTo", "Must be on or after endDateFrom.");
        }

        errors.ThrowIfAny();

        var contracts = db.Contracts.AsNoTracking();

        if (statusFilter is { } status)
        {
            contracts = contracts.Where(c => c.Status == status);
        }

        if (query.CounterpartyId is { } counterpartyId)
        {
            contracts = contracts.Where(c => c.CounterpartyId == counterpartyId);
        }

        if (!string.IsNullOrWhiteSpace(query.OwnerEmail))
        {
            var email = query.OwnerEmail.Trim().ToLowerInvariant();
            contracts = contracts.Where(c => c.Owner.Email == email);
        }

        if (query.AutoRenew is { } autoRenew)
        {
            contracts = contracts.Where(c => c.RenewalTerms.AutoRenew == autoRenew);
        }

        if (query.EndDateFrom is { } endFrom)
        {
            contracts = contracts.Where(c => c.EndDate >= endFrom);
        }

        if (query.EndDateTo is { } endTo)
        {
            contracts = contracts.Where(c => c.EndDate <= endTo);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = LikePattern.Contains(query.Search);
            contracts = contracts.Where(c =>
                EF.Functions.Like(c.Title, pattern, LikePattern.EscapeCharacter)
                || (c.Reference != null && EF.Functions.Like(c.Reference, pattern, LikePattern.EscapeCharacter)));
        }

        var joined =
            from c in contracts
            join cp in db.Counterparties on c.CounterpartyId equals cp.Id
            select new { Contract = c, CounterpartyName = cp.Name };

        var descending = query.Descending ?? false;
        var ordered = sortBy switch
        {
            ContractSortField.NoticeDeadline => descending ? joined.OrderByDescending(x => x.Contract.NoticeDeadline) : joined.OrderBy(x => x.Contract.NoticeDeadline),
            ContractSortField.Title => descending ? joined.OrderByDescending(x => x.Contract.Title) : joined.OrderBy(x => x.Contract.Title),
            ContractSortField.CreatedAt => descending ? joined.OrderByDescending(x => x.Contract.CreatedAt) : joined.OrderBy(x => x.Contract.CreatedAt),
            _ => descending ? joined.OrderByDescending(x => x.Contract.EndDate) : joined.OrderBy(x => x.Contract.EndDate),
        };

        var (total, items) = await ordered
            .ThenBy(x => x.Contract.Id)
            .Select(x => new ContractSummaryDto(
                x.Contract.Id,
                x.Contract.Title,
                x.Contract.Reference,
                x.Contract.CounterpartyId,
                x.CounterpartyName,
                x.Contract.Owner.Name,
                x.Contract.Owner.Email,
                x.Contract.Status,
                x.Contract.StartDate,
                x.Contract.EndDate,
                x.Contract.NoticeDeadline,
                x.Contract.RenewalTerms.AutoRenew,
                x.Contract.Value.Amount,
                x.Contract.Value.Currency,
                x.Contract.NoticeGivenOn))
            .ToPageAsync(page, pageSize, cancellationToken);

        return new PagedResult<ContractSummaryDto>(items, page, pageSize, total);
    }

    /// <summary>
    /// Active contracts whose notice deadline falls between today and today + N days (inclusive),
    /// soonest first. Contracts with notice already given are excluded unless requested.
    /// </summary>
    public async Task<PagedResult<UpcomingNoticeDeadlineDto>> GetUpcomingNoticeDeadlinesAsync(
        UpcomingNoticeDeadlinesQuery query, CancellationToken cancellationToken)
    {
        var errors = new ValidationErrors();
        var withinDays = query.WithinDays ?? DefaultDeadlineWindowDays;
        errors.Range("withinDays", withinDays, 0, MaxDeadlineWindowDays);
        var (page, pageSize) = Paging.Validate(query.Page, query.PageSize, errors);
        errors.ThrowIfAny();

        var today = clock.Today;
        var until = today.AddDays(withinDays);

        var contracts = db.Contracts.AsNoTracking().Where(c =>
            c.Status == ContractStatus.Active
            && c.NoticeDeadline >= today
            && c.NoticeDeadline <= until);

        if (query.IncludeNoticeGiven != true)
        {
            contracts = contracts.Where(c => c.NoticeGivenOn == null);
        }

        var (total, rows) = await (
                from c in contracts
                join cp in db.Counterparties on c.CounterpartyId equals cp.Id
                orderby c.NoticeDeadline, c.EndDate, c.Id
                select new
                {
                    c.Id,
                    c.Title,
                    c.Reference,
                    c.CounterpartyId,
                    CounterpartyName = cp.Name,
                    OwnerName = c.Owner.Name,
                    OwnerEmail = c.Owner.Email,
                    c.EndDate,
                    c.NoticeDeadline,
                    c.RenewalTerms.AutoRenew,
                    c.NoticeGivenOn,
                })
            .ToPageAsync(page, pageSize, cancellationToken);

        var items = rows
            .Select(r => new UpcomingNoticeDeadlineDto(
                r.Id,
                r.Title,
                r.Reference,
                r.CounterpartyId,
                r.CounterpartyName,
                r.OwnerName,
                r.OwnerEmail,
                r.EndDate,
                r.NoticeDeadline,
                r.NoticeDeadline.DayNumber - today.DayNumber,
                r.AutoRenew,
                r.NoticeGivenOn))
            .ToList();

        return new PagedResult<UpcomingNoticeDeadlineDto>(items, page, pageSize, total);
    }

    public async Task<IReadOnlyList<AuditEntryDto>> GetAuditLogAsync(Guid contractId, CancellationToken cancellationToken)
    {
        if (!await db.Contracts.AnyAsync(c => c.Id == contractId, cancellationToken))
        {
            throw new NotFoundException("Contract", contractId);
        }

        var entries = await db.AuditEntries
            .AsNoTracking()
            .Where(a => a.EntityType == nameof(Contract) && a.EntityId == contractId)
            .OrderBy(a => a.Id)
            .ToListAsync(cancellationToken);

        return entries
            .Select(a => new AuditEntryDto(
                a.Id,
                a.Action,
                a.Actor,
                a.OccurredAt,
                JsonSerializer.Deserialize<Dictionary<string, AuditValueChange>>(a.Changes, AuditJsonOptions) ?? []))
            .ToList();
    }

    private static ContractDto ToDto(Contract c, string counterpartyName, DateOnly today) => new(
        c.Id,
        c.Title,
        c.Reference,
        c.Description,
        c.CounterpartyId,
        counterpartyName,
        new OwnerDto(c.Owner.Name, c.Owner.Email),
        c.StartDate,
        c.EndDate,
        new MoneyDto(c.Value.Amount, c.Value.Currency),
        new RenewalTermsDto(c.RenewalTerms.AutoRenew, c.RenewalTerms.RenewalLengthMonths, c.RenewalTerms.NoticePeriodDays),
        c.Status,
        c.NoticeDeadline,
        c.Status == ContractStatus.Active ? c.NoticeDeadline.DayNumber - today.DayNumber : null,
        c.ActivatedOn,
        c.NoticeGivenOn,
        c.NoticeNote,
        c.TerminatedOn,
        c.TerminationReason,
        c.RenewalCount,
        c.Renewals
            .OrderBy(r => r.RenewalNumber)
            .Select(r => new RenewalHistoryDto(r.RenewalNumber, r.PreviousEndDate, r.NewStartDate, r.NewEndDate, r.RenewedOn))
            .ToList(),
        c.Version,
        c.CreatedAt,
        c.UpdatedAt);
}
