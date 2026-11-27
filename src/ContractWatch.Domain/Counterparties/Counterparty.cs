using ContractWatch.Domain.Common;

namespace ContractWatch.Domain.Counterparties;

/// <summary>The other party to a contract: a supplier, customer or partner.</summary>
public sealed class Counterparty : AggregateRoot
{
    public const int NameMaxLength = 200;
    public const int ContactNameMaxLength = 200;
    public const int EmailMaxLength = 254;

    private Counterparty()
    {
        Name = NormalizedName = string.Empty;
    }

    public string Name { get; private set; }

    /// <summary>Upper-cased, trimmed name used for case-insensitive uniqueness.</summary>
    public string NormalizedName { get; private set; }

    public string? ContactName { get; private set; }

    public string? ContactEmail { get; private set; }

    public static Counterparty Create(string name, string? contactName, string? contactEmail)
    {
        var counterparty = new Counterparty { Id = Guid.CreateVersion7() };
        counterparty.Apply(name, contactName, contactEmail);
        return counterparty;
    }

    public void Update(string name, string? contactName, string? contactEmail) => Apply(name, contactName, contactEmail);

    public static string Normalize(string name) => name.Trim().ToUpperInvariant();

    private void Apply(string name, string? contactName, string? contactEmail)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("counterparty.name_required", "Counterparty name is required.");
        }

        if (name.Trim().Length > NameMaxLength)
        {
            throw new DomainException("counterparty.name_too_long", $"Counterparty name cannot exceed {NameMaxLength} characters.");
        }

        Name = name.Trim();
        NormalizedName = Normalize(name);
        ContactName = string.IsNullOrWhiteSpace(contactName) ? null : contactName.Trim();
        ContactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim().ToLowerInvariant();
    }
}
