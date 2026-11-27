using ContractWatch.Application.Counterparties;

namespace ContractWatch.Api.Endpoints;

public static class CounterpartyEndpoints
{
    public static IEndpointRouteBuilder MapCounterpartyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/counterparties").WithTags("Counterparties");

        group.MapGet("/", async ([AsParameters] CounterpartyListQuery query, CounterpartyService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(query, ct)))
            .WithName("ListCounterparties")
            .ProducesValidationProblem();

        group.MapGet("/{id:guid}", async (Guid id, CounterpartyService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(id, ct)))
            .WithName("GetCounterparty")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", async (CounterpartyRequest request, CounterpartyService service, CancellationToken ct) =>
            {
                var created = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/api/counterparties/{created.Id}", created);
            })
            .WithName("CreateCounterparty")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{id:guid}", async (Guid id, CounterpartyRequest request, CounterpartyService service, CancellationToken ct) =>
                TypedResults.Ok(await service.UpdateAsync(id, request, ct)))
            .WithName("UpdateCounterparty")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }
}
