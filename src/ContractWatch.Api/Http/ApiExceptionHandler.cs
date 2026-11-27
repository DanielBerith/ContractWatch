using ContractWatch.Application.Common;
using ContractWatch.Domain.Common;
using ContractWatch.Domain.Contracts;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ContractWatch.Api.Http;

/// <summary>
/// Maps application and domain exceptions to RFC 9457 problem responses:
/// 400 malformed request, 404 not found, 409 invalid transition or conflict, 422 business rule violated.
/// Anything else falls through to the default handler (500, details hidden).
/// </summary>
internal sealed class ApiExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            RequestValidationException e => new HttpValidationProblemDetails(e.Errors.ToDictionary(x => x.Key, x => x.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "The request is invalid.",
            },
            BadHttpRequestException e => Problem(e.StatusCode, "The request could not be read.", e.Message, code: "request.malformed"),
            NotFoundException e => Problem(StatusCodes.Status404NotFound, "Resource not found.", e.Message, code: "not_found"),
            InvalidContractTransitionException e => Problem(StatusCodes.Status409Conflict, "Invalid status transition.", e.Message, e.Code, ("currentStatus", e.CurrentStatus.ToString())),
            ConflictException e => Problem(StatusCodes.Status409Conflict, "Conflict.", e.Message, e.Code),
            DbUpdateConcurrencyException => Problem(StatusCodes.Status409Conflict, "Concurrent modification.", "The resource was changed by another request. Reload it and try again.", "concurrency_conflict"),
            DomainException e => Problem(StatusCodes.Status422UnprocessableEntity, "Business rule violated.", e.Message, e.Code),
            _ => null,
        };

        if (problem is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static ProblemDetails Problem(int status, string title, string detail, string code, params (string Key, object Value)[] extensions)
    {
        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail };
        problem.Extensions["code"] = code;
        foreach (var (key, value) in extensions)
        {
            problem.Extensions[key] = value;
        }

        return problem;
    }
}
