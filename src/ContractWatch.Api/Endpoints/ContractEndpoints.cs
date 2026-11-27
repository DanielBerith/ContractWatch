using ContractWatch.Application.Contracts;

namespace ContractWatch.Api.Endpoints;

/// <summary>HTTP surface for contracts. Each handler binds input, calls one application method and returns its result.</summary>
public static class ContractEndpoints
{
    public static IEndpointRouteBuilder MapContractEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/contracts").WithTags("Contracts");

        group.MapGet("/", async ([AsParameters] ContractListQuery query, ContractQueries queries, CancellationToken ct) =>
                TypedResults.Ok(await queries.ListAsync(query, ct)))
            .WithName("ListContracts")
            .WithSummary("List contracts with filtering, sorting and paging.")
            .ProducesValidationProblem();

        group.MapGet("/upcoming-notice-deadlines", async ([AsParameters] UpcomingNoticeDeadlinesQuery query, ContractQueries queries, CancellationToken ct) =>
                TypedResults.Ok(await queries.GetUpcomingNoticeDeadlinesAsync(query, ct)))
            .WithName("ListUpcomingNoticeDeadlines")
            .WithSummary("Active contracts whose notice deadline falls within the next N days.")
            .ProducesValidationProblem();

        group.MapGet("/{id:guid}", async (Guid id, ContractQueries queries, CancellationToken ct) =>
                TypedResults.Ok(await queries.GetAsync(id, ct)))
            .WithName("GetContract")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/audit-log", async (Guid id, ContractQueries queries, CancellationToken ct) =>
                TypedResults.Ok(await queries.GetAuditLogAsync(id, ct)))
            .WithName("GetContractAuditLog")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", async (ContractRequest request, ContractService service, CancellationToken ct) =>
            {
                var created = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/api/contracts/{created.Id}", created);
            })
            .WithName("CreateContract")
            .WithSummary("Create a contract in Draft status.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPut("/{id:guid}", async (Guid id, ContractRequest request, ContractService service, CancellationToken ct) =>
                TypedResults.Ok(await service.UpdateAsync(id, request, ct)))
            .WithName("UpdateContract")
            .WithSummary("Edit a Draft or Active contract.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{id:guid}/activate", async (Guid id, ContractService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ActivateAsync(id, ct)))
            .WithName("ActivateContract")
            .WithSummary("Draft -> Active.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{id:guid}/notice", async (Guid id, GiveNoticeRequest? request, ContractService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GiveNoticeAsync(id, request, ct)))
            .WithName("GiveNotice")
            .WithSummary("Record notice on an Active contract so it expires instead of renewing.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{id:guid}/terminate", async (Guid id, TerminateContractRequest? request, ContractService service, CancellationToken ct) =>
                TypedResults.Ok(await service.TerminateAsync(id, request, ct)))
            .WithName("TerminateContract")
            .WithSummary("Active -> Terminated, with a mandatory reason.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }
}
