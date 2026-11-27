using ContractWatch.Domain.Common;

namespace ContractWatch.Domain.Contracts;

/// <summary>
/// The person accountable for a contract. Until user accounts exist this is a name and email,
/// which is also what future notifications will be sent to.
/// </summary>
public sealed record ContractOwner
{
    public const int NameMaxLength = 200;
    public const int EmailMaxLength = 254;

    private ContractOwner()
    {
    }

    public string Name { get; private init; } = string.Empty;

    public string Email { get; private init; } = string.Empty;

    public static ContractOwner Create(string name, string email)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > NameMaxLength)
        {
            throw new DomainException(ContractErrors.InvalidOwner, $"Owner name is required and cannot exceed {NameMaxLength} characters.");
        }

        var trimmedEmail = email?.Trim() ?? string.Empty;
        var at = trimmedEmail.IndexOf('@');
        if (at <= 0 || at == trimmedEmail.Length - 1 || trimmedEmail.Length > EmailMaxLength || trimmedEmail.Any(char.IsWhiteSpace))
        {
            throw new DomainException(ContractErrors.InvalidOwner, "Owner email must be a valid email address.");
        }

        return new ContractOwner { Name = name.Trim(), Email = trimmedEmail.ToLowerInvariant() };
    }
}
