using ContractWatch.Application.Abstractions;
using ContractWatch.Application.Common;
using ContractWatch.Domain.Contracts;
using Microsoft.EntityFrameworkCore;

namespace ContractWatch.Application.Contracts;

/// <summary>
/// Contract commands. Validates the request shape, loads the aggregate, calls the domain method
/// that owns the rule, and saves. No business rules live here.
/// </summary>
public sealed class ContractService(IContractWatchDbContext db, ContractQueries queries, BusinessClock clock)
{
    public async Task<ContractDto> CreateAsync(ContractRequest request, CancellationToken cancellationToken)
    {
        var details = await BuildDetailsAsync(request, cancellationToken);

        var contract = Contract.Create(details);
        db.Contracts.Add(contract);
        await db.SaveChangesAsync(cancellationToken);

        return await queries.GetAsync(contract.Id, cancellationToken);
    }

    public async Task<ContractDto> UpdateAsync(Guid id, ContractRequest request, CancellationToken cancellationToken)
    {
        var contract = await LoadAsync(id, cancellationToken);
        var details = await BuildDetailsAsync(request, cancellationToken);

        contract.Update(details);
        await db.SaveChangesAsync(cancellationToken);

        return await queries.GetAsync(id, cancellationToken);
    }

    public Task<ContractDto> ActivateAsync(Guid id, CancellationToken cancellationToken) =>
        ExecuteAsync(id, contract => contract.Activate(clock.Today), cancellationToken);

    public Task<ContractDto> GiveNoticeAsync(Guid id, GiveNoticeRequest? request, CancellationToken cancellationToken)
    {
        var errors = new ValidationErrors();
        errors.MaxLength("note", request?.Note, Contract.NoteMaxLength);
        errors.ThrowIfAny();

        var today = clock.Today;
        return ExecuteAsync(id, contract => contract.GiveNotice(request?.GivenOn ?? today, request?.Note, today), cancellationToken);
    }

    public Task<ContractDto> TerminateAsync(Guid id, TerminateContractRequest? request, CancellationToken cancellationToken)
    {
        var errors = new ValidationErrors();
        errors.RequiredString("reason", request?.Reason, Contract.NoteMaxLength);
        errors.ThrowIfAny();

        return ExecuteAsync(id, contract => contract.Terminate(request!.Reason!, clock.Today), cancellationToken);
    }

    private async Task<ContractDto> ExecuteAsync(Guid id, Action<Contract> action, CancellationToken cancellationToken)
    {
        var contract = await LoadAsync(id, cancellationToken);
        action(contract);
        await db.SaveChangesAsync(cancellationToken);
        return await queries.GetAsync(id, cancellationToken);
    }

    private async Task<Contract> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Contracts.SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException("Contract", id);

    private async Task<ContractDetails> BuildDetailsAsync(ContractRequest request, CancellationToken cancellationToken)
    {
        var errors = new ValidationErrors();

        errors.RequiredString("title", request.Title, Contract.TitleMaxLength);
        errors.MaxLength("reference", request.Reference, Contract.ReferenceMaxLength);
        errors.MaxLength("description", request.Description, Contract.DescriptionMaxLength);

        if (request.CounterpartyId is null || request.CounterpartyId == Guid.Empty)
        {
            errors.Add("counterpartyId", "This field is required.");
        }

        errors.RequiredString("owner.name", request.Owner?.Name, ContractOwner.NameMaxLength);
        errors.Email("owner.email", request.Owner?.Email, ContractOwner.EmailMaxLength, required: true);

        errors.Required("startDate", request.StartDate);
        errors.Required("endDate", request.EndDate);
        if (request.StartDate is { } start && request.EndDate is { } end && end <= start)
        {
            errors.Add("endDate", "End date must be after start date.");
        }

        errors.Required("value.amount", request.Value?.Amount);
        if (request.Value?.Amount < 0)
        {
            errors.Add("value.amount", "Must be zero or greater.");
        }

        var currency = request.Value?.Currency?.Trim();
        if (string.IsNullOrEmpty(currency))
        {
            errors.Add("value.currency", "This field is required.");
        }
        else if (currency.Length != 3 || !currency.All(char.IsAsciiLetter))
        {
            errors.Add("value.currency", "Must be a three-letter ISO 4217 code, for example EUR.");
        }

        var terms = request.RenewalTerms;
        errors.Required("renewalTerms.autoRenew", terms?.AutoRenew);
        errors.Required("renewalTerms.noticePeriodDays", terms?.NoticePeriodDays);
        errors.Range("renewalTerms.noticePeriodDays", terms?.NoticePeriodDays, 0, RenewalTerms.MaxNoticePeriodDays);
        if (terms?.AutoRenew == true && terms.RenewalLengthMonths is null)
        {
            errors.Add("renewalTerms.renewalLengthMonths", "Required when autoRenew is true.");
        }

        errors.Range("renewalTerms.renewalLengthMonths", terms?.RenewalLengthMonths, 1, RenewalTerms.MaxRenewalLengthMonths);

        errors.ThrowIfAny();

        var counterpartyId = request.CounterpartyId!.Value;
        if (!await db.Counterparties.AnyAsync(c => c.Id == counterpartyId, cancellationToken))
        {
            errors.Add("counterpartyId", $"Counterparty '{counterpartyId}' does not exist.");
            errors.ThrowIfAny();
        }

        return new ContractDetails(
            request.Title!,
            request.Reference,
            request.Description,
            counterpartyId,
            ContractOwner.Create(request.Owner!.Name!, request.Owner.Email!),
            request.StartDate!.Value,
            request.EndDate!.Value,
            Money.Of(request.Value!.Amount!.Value, currency!),
            RenewalTerms.Create(terms!.AutoRenew!.Value, terms.RenewalLengthMonths, terms.NoticePeriodDays!.Value));
    }
}
