using ContractWatch.Application.Abstractions;

namespace ContractWatch.Api.Http;

/// <summary>
/// Resolves the audit actor from the current request. There is no authentication yet, so API
/// changes are recorded as "anonymous"; once authentication is added the user name appears
/// automatically. Work outside a request (the lifecycle job, seeding) is recorded as "system".
/// </summary>
internal sealed class HttpContextCurrentActor(IHttpContextAccessor httpContextAccessor) : ICurrentActor
{
    public string Name => httpContextAccessor.HttpContext switch
    {
        null => "system",
        { User.Identity: { IsAuthenticated: true, Name: { Length: > 0 } userName } } => userName,
        _ => "anonymous",
    };
}
