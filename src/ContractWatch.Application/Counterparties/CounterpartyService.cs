using ContractWatch.Application.Abstractions;
using ContractWatch.Application.Common;
using ContractWatch.Domain.Counterparties;
using Microsoft.EntityFrameworkCore;

namespace ContractWatch.Application.Counterparties;

public sealed class CounterpartyService(IContractWatchDbContext db)
{
    public async Task<CounterpartyDto> CreateAsync(CounterpartyRequest request, CancellationToken cancellationToken)
    {
        Validate(request);
        await EnsureNameIsUniqueAsync(request.Name!, excludeId: null, cancellationToken);

        var counterparty = Counterparty.Create(request.Name!, request.ContactName, request.ContactEmail);
        db.Counterparties.Add(counterparty);
        await db.SaveChangesAsync(cancellationToken);

        return ToDto(counterparty);
    }

    public async Task<CounterpartyDto> UpdateAsync(Guid id, CounterpartyRequest request, CancellationToken cancellationToken)
    {
        var counterparty = await db.Counterparties.SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException("Counterparty", id);

        Validate(request);
        await EnsureNameIsUniqueAsync(request.Name!, excludeId: id, cancellationToken);

        counterparty.Update(request.Name!, request.ContactName, request.ContactEmail);
        await db.SaveChangesAsync(cancellationToken);

        return ToDto(counterparty);
    }

    public async Task<CounterpartyDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var counterparty = await db.Counterparties.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException("Counterparty", id);

        return ToDto(counterparty);
    }

    public async Task<PagedResult<CounterpartyDto>> ListAsync(CounterpartyListQuery query, CancellationToken cancellationToken)
    {
        var errors = new ValidationErrors();
        var (page, pageSize) = Paging.Validate(query.Page, query.PageSize, errors);
        errors.ThrowIfAny();

        var counterparties = db.Counterparties.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = LikePattern.Contains(query.Search);
            counterparties = counterparties.Where(c => EF.Functions.Like(c.Name, pattern, LikePattern.EscapeCharacter));
        }

        var (total, items) = await counterparties
            .OrderBy(c => c.NormalizedName)
            .ThenBy(c => c.Id)
            .ToPageAsync(page, pageSize, cancellationToken);

        return new PagedResult<CounterpartyDto>(items.Select(ToDto).ToList(), page, pageSize, total);
    }

    private static void Validate(CounterpartyRequest request)
    {
        var errors = new ValidationErrors();
        errors.RequiredString("name", request.Name, Counterparty.NameMaxLength);
        errors.MaxLength("contactName", request.ContactName, Counterparty.ContactNameMaxLength);
        errors.Email("contactEmail", request.ContactEmail, Counterparty.EmailMaxLength, required: false);
        errors.ThrowIfAny();
    }

    private async Task EnsureNameIsUniqueAsync(string name, Guid? excludeId, CancellationToken cancellationToken)
    {
        var normalized = Counterparty.Normalize(name);
        var taken = await db.Counterparties.AnyAsync(
            c => c.NormalizedName == normalized && (excludeId == null || c.Id != excludeId),
            cancellationToken);

        if (taken)
        {
            throw new ConflictException("counterparty.duplicate_name", $"A counterparty named '{name.Trim()}' already exists.");
        }
    }

    private static CounterpartyDto ToDto(Counterparty c) =>
        new(c.Id, c.Name, c.ContactName, c.ContactEmail, c.CreatedAt, c.UpdatedAt);
}
