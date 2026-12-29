using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Intelligence;
using ZubeClaim.Application.Security;

namespace ZubeClaim.Api.Endpoints;

public sealed record HintAnswerRequest(bool IsUseful, [property: Required, StringLength(1000)] string Note);
public sealed record CorrectionRequest([property: Required, StringLength(200)] string Value);

/// <summary>What the computer noticed. There is no address here that changes a claim.</summary>
public sealed class HintEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/claims/{id:guid}/hints", async Task<Results<Ok<HintsView>, NotFound>> (Guid id, IActorAccessor actors, IHintService service, CancellationToken cancel) =>
            await service.GetAsync(actors.Current!, id, cancel) is { } hints ? TypedResults.Ok(hints) : TypedResults.NotFound())
            .RequireAuthorization(Policies.HintReaders);

        var review = endpoints.MapGroup("/api/v1/claims/{id:guid}").RequireAuthorization(Policies.ClaimsReviewer);
        review.MapPost("/hints/{hintId:guid}/answer", async (Guid id, Guid hintId, HintAnswerRequest request, IActorAccessor actors, IHintService service, CancellationToken cancel) =>
            Done(await service.ReviewAsync(actors.Current!, id, hintId, request.IsUseful, request.Note, cancel)));
        review.MapPost("/readings/{valueId:guid}/correction", async (Guid id, Guid valueId, CorrectionRequest request, IActorAccessor actors, IHintService service, CancellationToken cancel) =>
            Done(await service.CorrectAsync(actors.Current!, id, valueId, request.Value, cancel)));
        review.MapPost("/hints/retry", async (Guid id, IActorAccessor actors, IHintService service, CancellationToken cancel) =>
            Done(await service.RetryAsync(actors.Current!, id, cancel)));
    }

    private static Results<NoContent, NotFound> Done(bool done) => done ? TypedResults.NoContent() : TypedResults.NotFound();
}
