using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Authorizations;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Api.Endpoints;

public sealed record RequestedServiceRequest(
    [property: Required, StringLength(30)] string ServiceCode,
    [property: Range(1, 100)] int Quantity,
    [property: Required, RegularExpression(Money.Pattern)] string UnitPrice, EyeSide Eye = EyeSide.NotStated);
public sealed record NewAuthorizationRequest(Guid EligibilityCheckId, [property: Required, StringLength(1000)] string Reason,
    [property: StringLength(1000)] string? LateReason, [property: Required, MaxLength(AuthorizationLine.Most)] IReadOnlyList<RequestedServiceRequest> Services);
public sealed record AuthorizationDecisionRequest(int Version, [property: StringLength(1000)] string? Note,
    [property: Required, MaxLength(AuthorizationLine.Most)] IReadOnlyList<LineAmountRequest> Lines);
public sealed record AuthorizationDaysRequest([property: Range(7, 90)] int Days);
public sealed record AuthorizationDaysResponse(int Days);

public sealed record AuthorizableServiceResponse(string Code, string Description, string PriceLimit, bool AsksEye);
public sealed record AuthorizationLineResponse(Guid Id, string ServiceCode, string Description, int Quantity, string UnitPrice, string Amount,
    CoverageReason? Finding, string? Most, string? Suggested, BenefitRoomResponse? Benefit, EyeSide Eye, GlassesPart? Part);
public sealed record AuthorizedLineResponse(Guid LineId, int Units, string Allowed, string MemberPays, string InsurerPays);
public sealed record AuthorizationDecisionResponse(int Round, AuthorizationState Outcome, string? Note, string InsurerPays, DateTimeOffset DecidedAt,
    bool NeedsSecondApproval, bool? SecondReviewerAgreed, string? SecondReviewerNote, bool ByMe, IReadOnlyList<AuthorizedLineResponse> Lines);
public sealed record AuthorizationResponse(AuthorizationSummary Summary, string PlanName, int Version, string Reason, string? LateReason, DateOnly? ValidFrom,
    Guid? ClaimId, string? LimitLeft, IReadOnlyList<AuthorizationLineResponse> Lines, IReadOnlyList<AuthorizationDecisionResponse> Decisions,
    IReadOnlyList<AuthorizationEventView> History, IReadOnlyList<AuthorizationOverlap> Overlaps,
    IReadOnlyList<TreatmentNoteView> Treated, IReadOnlyList<AuthorizationFileView> Files, WithdrawalView? Withdrawal, bool CanWithdraw);

public sealed class AuthorizationEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        const string root = "/api/v1/authorizations";
        var read = endpoints.MapGroup(root).RequireAuthorization(Policies.InsurerOrInsuranceDesk);
        read.MapGet("/", async (IActorAccessor actors, IAuthorizationService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.ListAsync(actors.Current!, cancel)));
        read.MapGet("/{id:guid}", async Task<Results<Ok<AuthorizationResponse>, NotFound>> (Guid id, IActorAccessor actors, IAuthorizationService service, CancellationToken cancel) =>
            await service.GetAsync(actors.Current!, id, cancel) is { } found ? TypedResults.Ok(Describe(found)) : TypedResults.NotFound());

        var clinic = endpoints.MapGroup(root).RequireAuthorization(Policies.InsuranceDesk);
        clinic.MapGet("/services/{checkId:guid}", async (Guid checkId, IActorAccessor actors, IAuthorizationService service, CancellationToken cancel) =>
            TypedResults.Ok((await service.ListServicesAsync(actors.Current!, checkId, cancel)).Select(s => new AuthorizableServiceResponse(s.Code, s.Description, Money.Write(s.Price), s.AsksEye))));
        clinic.MapPost("/", async Task<Results<Created<CreatedResponse>, NotFound>> (NewAuthorizationRequest request,
            [FromHeader(Name = "Idempotency-Key")] Guid key, IActorAccessor actors, IAuthorizationService service, CancellationToken cancel) =>
            await service.RequestAsync(actors.Current!, new NewAuthorization(request.EligibilityCheckId, request.Reason, request.LateReason,
                [.. request.Services.Select(s => new RequestedService(s.ServiceCode, s.Quantity, Money.Read(s.UnitPrice), s.Eye))]), key, cancel) is { } id
                ? TypedResults.Created($"{root}/{id}", new CreatedResponse(id))
                : TypedResults.NotFound());
        clinic.MapPost("/{id:guid}/answer", async (Guid id, MessageRequest request, IActorAccessor actors, IAuthorizationService service, CancellationToken cancel) =>
            Done(await service.AnswerAsync(actors.Current!, id, request.Version, request.Message, cancel)));
        clinic.MapPost("/{id:guid}/cancel", async (Guid id, VersionOnlyRequest request, IActorAccessor actors, IAuthorizationService service, CancellationToken cancel) =>
            Done(await service.CancelAsync(actors.Current!, id, request.Version, cancel)));

        var review = endpoints.MapGroup(root).RequireAuthorization(Policies.ClaimsReviewer);
        review.MapPost("/{id:guid}/take", async (Guid id, VersionOnlyRequest request, IActorAccessor actors, IAuthorizationService service, CancellationToken cancel) =>
            Done(await service.TakeAsync(actors.Current!, id, request.Version, cancel)));
        review.MapPost("/{id:guid}/ask", async (Guid id, MessageRequest request, IActorAccessor actors, IAuthorizationService service, CancellationToken cancel) =>
            Done(await service.AskAsync(actors.Current!, id, request.Version, request.Message, cancel)));
        review.MapPost("/{id:guid}/decisions", DecideAsync);
        review.MapPost("/{id:guid}/confirm", async (Guid id, ConfirmRequest request, IActorAccessor actors, IAuthorizationService service, CancellationToken cancel) =>
            Done(await service.ConfirmAsync(actors.Current!, id, request.Version, request.Agreed, request.Note, cancel)));
        endpoints.MapPost(root + "/{id:guid}/release", async (Guid id, VersionOnlyRequest request, IActorAccessor actors, IAuthorizationService service, CancellationToken cancel) =>
            Done(await service.ReleaseAsync(actors.Current!, id, request.Version, cancel))).RequireAuthorization(Policies.InsurerStaff);

        endpoints.MapGet("/api/v1/insurer-settings/authorization-days", async (IActorAccessor actors, IAuthorizationService service, CancellationToken cancel) =>
            TypedResults.Ok(new AuthorizationDaysResponse(await service.GetValidDaysAsync(actors.Current!, cancel)))).RequireAuthorization(Policies.InsurerStaff);
        endpoints.MapPost("/api/v1/insurer-settings/authorization-days", async (AuthorizationDaysRequest request, IActorAccessor actors, IAuthorizationService service, CancellationToken cancel) =>
        {
            await service.SetValidDaysAsync(actors.Current!, request.Days, cancel);
            return TypedResults.NoContent();
        }).RequireAuthorization(Policies.InsurerAdministrator);
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DecideAsync(
        Guid id, AuthorizationDecisionRequest request, IActorAccessor actors, IAuthorizationService service, CancellationToken cancel)
    {
        if (request.Lines.DistinctBy(l => l.LineId).Count() != request.Lines.Count)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest);
        }

        return await service.DecideAsync(actors.Current!, id, request.Version, request.Lines.ToDictionary(l => l.LineId, l => Money.Read(l.Allowed)), request.Note, cancel)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }

    private static AuthorizationResponse Describe(AuthorizationView a) => new(a.Summary, a.PlanName, a.Version, a.Reason, a.LateReason, a.ValidFrom, a.ClaimId, Text(a.LimitLeft),
        [.. a.Lines.Select(l => new AuthorizationLineResponse(l.Id, l.ServiceCode, l.Description, l.Quantity, Money.Write(l.UnitPrice), Money.Write(l.Amount), l.Finding, Text(l.Most), Text(l.Suggested),
            BenefitRoomResponse.From(l.Benefit), l.Eye, l.Part))],
        [.. a.Decisions.Select(d => new AuthorizationDecisionResponse(d.Round, d.Outcome, d.Note, Money.Write(d.InsurerPays), d.DecidedAt, d.NeedsSecondApproval, d.SecondReviewerAgreed,
            d.SecondReviewerNote, d.ByMe, [.. d.Lines.Select(l => new AuthorizedLineResponse(l.LineId, l.Units, Money.Write(l.Allowed), Money.Write(l.MemberPays), Money.Write(l.InsurerPays)))]))],
        a.History, a.Overlaps, a.Treated, a.Files, a.Withdrawal, a.CanWithdraw);

    private static string? Text(decimal? amount) => amount is { } value ? Money.Write(value) : null;

    private static Results<NoContent, NotFound> Done(bool done) => done ? TypedResults.NoContent() : TypedResults.NotFound();
}
