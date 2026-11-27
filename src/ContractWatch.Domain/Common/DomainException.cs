namespace ContractWatch.Domain.Common;

/// <summary>A business rule was violated. <see cref="Code"/> is stable and safe to expose to API clients.</summary>
public class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
