using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Coverage;
using ZubeClaim.Application.Security;
using ZubeClaim.Application.Visits;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Visits;

namespace ZubeClaim.Api.Endpoints;

public sealed record NewVisitRequest(Guid EligibilityCheckId);
public sealed record VisitLineRequest([property: Required, StringLength(30)] string ServiceCode, [property: Range(1, 1000)] int Quantity,
    [property: Required, RegularExpression(Money.Pattern)] string UnitPrice, EyeSide Eye = EyeSide.NotStated);
public sealed record VisitContentRequest(int Version, [property: StringLength(100)] string? ReferredBy, DateOnly? ReferredOn,
    [property: Required, MaxLength(VisitLine.Most)] IReadOnlyList<VisitLineRequest> Lines);
public sealed record VisitAuthorizationRequest([property: Required, StringLength(1000)] string Reason, [property: StringLength(1000)] string? LateReason,
    [property: Required, MaxLength(10)] IReadOnlyList<Guid> LineIds);
public sealed record VisitClaimRequest(bool Again = false);

public sealed record VisitSummaryResponse(Guid Id, string Insurer, string MemberNumber, DateOnly ServiceDate, VisitState State, bool IsUsable, string Total, DateTimeOffset CreatedAt);
public sealed record VisitLineResponse(Guid Id, string ServiceCode, string Description, int Quantity, string UnitPrice, string Amount, EyeSide Eye);
public sealed record VisitResponse(Guid Id, string Insurer, string MemberNumber, string PlanName, DateOnly ServiceDate, DateOnly LastDay, VisitState State, bool IsUsable, int Version,
    DateTimeOffset CheckedUntil, string? ReferredBy, DateOnly? ReferredOn, string Total, IReadOnlyList<VisitLineResponse> Lines, IReadOnlyList<VisitRequestView> Requests, VisitClaimView? Claim);
public sealed record VisitCheckResponse(CoverageOutcome Outcome, CoverageReason Reason);

public sealed class VisitEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        const string root = "/api/v1/visits";
        var visits = endpoints.MapGroup(root).RequireAuthorization(Policies.FrontDesk);
        var desk = endpoints.MapGroup(root).RequireAuthorization(Policies.InsuranceDesk);
        visits.MapGet("/", async (IActorAccessor actors, IVisitService service, CancellationToken cancel) =>
            TypedResults.Ok((await service.ListAsync(actors.Current!, cancel)).Select(v => new VisitSummaryResponse(v.Id, v.Insurer, v.MemberNumber, v.ServiceDate, v.State, v.IsUsable, Money.Write(v.Total), v.CreatedAt))));
        visits.MapGet("/{id:guid}", async Task<Results<Ok<VisitResponse>, NotFound>> (Guid id, IActorAccessor actors, IVisitService service, CancellationToken cancel) =>
            await service.GetAsync(actors.Current!, id, cancel) is { } found ? TypedResults.Ok(Describe(found)) : TypedResults.NotFound());
        visits.MapGet("/{id:guid}/services", async Task<Results<Ok<IReadOnlyList<VisitServiceView>>, NotFound>> (Guid id, IActorAccessor actors, IVisitService service, CancellationToken cancel) =>
            await service.ListServicesAsync(actors.Current!, id, cancel) is { } found ? TypedResults.Ok(found) : TypedResults.NotFound());
        visits.MapPost("/", async Task<Results<Created<CreatedResponse>, NotFound>> (NewVisitRequest request, IActorAccessor actors, IVisitService service, CancellationToken cancel) =>
            Created(root, await service.OpenAsync(actors.Current!, request.EligibilityCheckId, cancel)));
        visits.MapPost("/{id:guid}/content", async (Guid id, VisitContentRequest request, IActorAccessor actors, IVisitService service, CancellationToken cancel) =>
            Done(await service.SetContentAsync(actors.Current!, id, request.Version, new VisitContent(request.ReferredBy, request.ReferredOn,
                [.. request.Lines.Select(l => new NewVisitLine(l.ServiceCode, l.Quantity, Money.Read(l.UnitPrice), l.Eye))]), cancel)));
        visits.MapPost("/{id:guid}/check", async Task<Results<Ok<VisitCheckResponse>, NotFound, ForbidHttpResult, StatusCodeHttpResult>> (
            Guid id, VersionOnlyRequest request, IActorAccessor actors, IVisitService service, CancellationToken cancel) =>
            await service.CheckAgainAsync(actors.Current!, id, request.Version, cancel) switch
            {
                null => TypedResults.NotFound(),
                { Status: EligibilityStatus.Answered, Answer: { } answer } => TypedResults.Ok(new VisitCheckResponse(answer.Outcome, answer.Reason)),
                { Status: EligibilityStatus.NoContract } => TypedResults.Forbid(),
                _ => TypedResults.StatusCode(StatusCodes.Status429TooManyRequests),
            });
        desk.MapPost("/{id:guid}/authorizations", async Task<Results<Created<CreatedResponse>, NotFound>> (Guid id, VisitAuthorizationRequest request,
            [FromHeader(Name = "Idempotency-Key")] Guid key, IActorAccessor actors, IVisitService service, CancellationToken cancel) =>
            Created("/api/v1/authorizations", await service.RequestAsync(actors.Current!, id, request.LineIds, request.Reason, request.LateReason, key, cancel)));
        desk.MapPost("/{id:guid}/claim", async Task<Results<Created<CreatedResponse>, NotFound>> (Guid id, VisitClaimRequest request, IActorAccessor actors, IVisitService service, CancellationToken cancel) =>
            Created("/api/v1/claims", await service.PrepareClaimAsync(actors.Current!, id, request.Again, cancel)));
        visits.MapPost("/{id:guid}/close", async (Guid id, VersionOnlyRequest request, IActorAccessor actors, IVisitService service, CancellationToken cancel) =>
            Done(await service.CloseAsync(actors.Current!, id, request.Version, cancel)));
    }

    private static VisitResponse Describe(VisitView v) => new(v.Id, v.Insurer, v.MemberNumber, v.PlanName, v.ServiceDate, v.LastDay, v.State, v.IsUsable, v.Version, v.CheckedUntil, v.ReferredBy, v.ReferredOn,
        Money.Write(v.Lines.Sum(l => l.Amount)), [.. v.Lines.Select(l => new VisitLineResponse(l.Id, l.ServiceCode, l.Description, l.Quantity, Money.Write(l.UnitPrice), Money.Write(l.Amount), l.Eye))], v.Requests, v.Claim);

    private static Results<Created<CreatedResponse>, NotFound> Created(string root, Guid? id) =>
        id is { } made ? TypedResults.Created($"{root}/{made}", new CreatedResponse(made)) : TypedResults.NotFound();

    private static Results<NoContent, NotFound> Done(bool done) => done ? TypedResults.NoContent() : TypedResults.NotFound();
}
