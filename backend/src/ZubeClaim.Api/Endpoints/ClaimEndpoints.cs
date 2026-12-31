using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Claims;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Api.Endpoints;

public sealed record NewClaimRequest(Guid EligibilityCheckId);
public sealed record ClaimLineRequest(
    [property: Required, StringLength(30)] string ServiceCode,
    [property: Required, StringLength(200)] string Description,
    [property: Range(1, 1000)] int Quantity,
    [property: Required, RegularExpression(Money.Pattern)] string UnitPrice, EyeSide Eye = EyeSide.NotStated, Guid? AuthorizationId = null);
public sealed record ClaimContentRequest(int Version, [property: StringLength(1000)] string? Note,
    [property: Required, MaxLength(ClaimLine.Most)] IReadOnlyList<ClaimLineRequest> Lines);
public sealed record UseAuthorizationRequest(int Version, Guid AuthorizationId, bool Remove = false);
public sealed record SubmitRequest(int Revision);
public sealed record VersionOnlyRequest(int Version);
public sealed record MessageRequest(int Version, [property: Required, StringLength(1000)] string Message);
public sealed record ConfirmRequest(int Version, bool Agreed, [property: StringLength(1000)] string? Note);
public sealed record LineAmountRequest(Guid LineId, [property: Required, RegularExpression(Money.Pattern)] string Allowed);
public sealed record DecisionRequest(int Version, DecisionReason Reason, [property: StringLength(1000)] string? Note,
    [property: Required, MaxLength(ClaimLine.Most)] IReadOnlyList<LineAmountRequest> Lines);

public sealed record ClaimSummaryResponse(Guid Id, string Partner, string MemberNumber, DateOnly ServiceDate, ClaimState State,
    string Total, bool IsMine, DateTimeOffset CreatedAt);
public sealed record ClaimLineResponse(Guid Id, string ServiceCode, string Description, int Quantity, string UnitPrice, string Amount,
    CoverageReason? Finding, string? Most, string? Suggested, BenefitRoomResponse? Benefit, EyeSide Eye, GlassesPart? Part, Guid? AuthorizationId);
public sealed record LargerRoomResponse(string Name, string? AmountLeft);
public sealed record BenefitRoomResponse(string Name, int? UnitsLeft, string? AmountLeft, int? FramesLeft, int? LensesLeft, LargerRoomResponse? Larger)
{
    public static BenefitRoomResponse? From(BenefitRoom? room) => room is null ? null : new(room.Name, room.UnitsLeft, Text(room.AmountLeft), room.FramesLeft, room.LensesLeft,
        room.Larger is { } above ? new LargerRoomResponse(above.Name, Text(above.AmountLeft)) : null);

    private static string? Text(decimal? amount) => amount is { } value ? Money.Write(value) : null;
}
public sealed record ClaimRevisionResponse(int Number, string? Note, string Total, DateTimeOffset? SubmittedAt, IReadOnlyList<ClaimLineResponse> Lines);
public sealed record ClaimDecisionResponse(int Round, ClaimState Outcome, DecisionReason Reason, string? Note, string Submitted,
    string Allowed, string MemberPays, string InsurerPays, DateTimeOffset DecidedAt,
    bool NeedsSecondApproval, bool? SecondReviewerAgreed, string? SecondReviewerNote, bool ByMe);
public sealed record ClaimPaymentResponse(bool IsReversal, string Amount, string Reference, DateTimeOffset CompletedAt);
public sealed record ClaimResponse(Guid Id, string Partner, string MemberNumber, string PlanName, DateOnly ServiceDate, ClaimState State,
    int Version, bool IsMine, string Currency, string? LimitLeft, IReadOnlyList<ClaimRevisionResponse> Revisions,
    IReadOnlyList<ClaimDocumentView> Documents, IReadOnlyList<ClaimDecisionResponse> Decisions, IReadOnlyList<ClaimEventView> History,
    bool IsAccepted, IReadOnlyList<ClaimPaymentResponse> Payments, ClaimAuthorizationView Authorization, Guid? VisitId);
public sealed record ScanResponse(ScanStatus Scan);

/// <summary>For billing: amounts and decisions only.</summary>
public sealed record ClaimMoneyResponse(Guid Id, string Partner, string MemberNumber, DateOnly ServiceDate, ClaimState State, int Version, string Total, bool IsAccepted,
    IReadOnlyList<ClaimMoneyDecisionResponse> Decisions, IReadOnlyList<ClaimPaymentResponse> Payments);
public sealed record ClaimMoneyDecisionResponse(int Number, ClaimState Outcome, string Submitted, string Allowed, string MemberPays, string InsurerPays, DateTimeOffset At);

public sealed class ClaimEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var claims = endpoints.MapGroup("/api/v1/claims").RequireAuthorization(Policies.InsurerOrInsuranceDesk);
        var money = endpoints.MapGroup("/api/v1/claims").RequireAuthorization(Policies.ClaimMoney);
        var list = endpoints.MapGroup("/api/v1/claims").RequireAuthorization(Policies.InsurerOrClaimMoney);
        list.MapGet("/", async (IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            TypedResults.Ok((await service.ListAsync(actors.Current!, cancel)).Select(c => new ClaimSummaryResponse(
                c.Id, c.Partner, c.MemberNumber, c.ServiceDate, c.State, Money.Write(c.Total), c.IsMine, c.CreatedAt))));
        claims.MapGet("/{id:guid}", async Task<Results<Ok<ClaimResponse>, NotFound>> (Guid id, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            await service.GetAsync(actors.Current!, id, cancel) is { } claim ? TypedResults.Ok(Describe(claim)) : TypedResults.NotFound());
        claims.MapGet("/{id:guid}/documents/{documentId:guid}/content", OpenAsync);

        var clinic = endpoints.MapGroup("/api/v1/claims").RequireAuthorization(Policies.InsuranceDesk);
        clinic.MapPost("/", async Task<Results<Created<CreatedResponse>, NotFound>> (NewClaimRequest request,
            [FromHeader(Name = "Idempotency-Key")] Guid key, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            await service.CreateAsync(actors.Current!, request.EligibilityCheckId, key, cancel) is { } id
                ? TypedResults.Created($"/api/v1/claims/{id}", new CreatedResponse(id))
                : TypedResults.NotFound());
        clinic.MapPost("/{id:guid}/content", async (Guid id, ClaimContentRequest request, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            Done(await service.SetContentAsync(actors.Current!, id, request.Version, request.Note,
                [.. request.Lines.Select(l => new NewClaimLine(l.ServiceCode, l.Description, l.Quantity, Money.Read(l.UnitPrice), l.Eye, l.AuthorizationId))], cancel)));
        clinic.MapGet("/{id:guid}/authorizations", async Task<Results<Ok<IReadOnlyList<UsableAuthorization>>, NotFound>> (Guid id, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            await service.ListAuthorizationsAsync(actors.Current!, id, cancel) is { } usable ? TypedResults.Ok(usable) : TypedResults.NotFound());
        clinic.MapPost("/{id:guid}/authorization", async (Guid id, UseAuthorizationRequest request, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            Done(await service.UseAuthorizationAsync(actors.Current!, id, request.Version, request.AuthorizationId, request.Remove, cancel)));
        clinic.MapPost("/{id:guid}/submit", async (Guid id, SubmitRequest request, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            Done(await service.SubmitAsync(actors.Current!, id, request.Revision, cancel)));
        clinic.MapPost("/{id:guid}/cancel", async (Guid id, VersionOnlyRequest request, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            Done(await service.CancelAsync(actors.Current!, id, request.Version, cancel)));
        clinic.MapPost("/{id:guid}/appeal", async (Guid id, MessageRequest request, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            Done(await service.AppealAsync(actors.Current!, id, request.Version, request.Message, cancel)));
        clinic.MapPost("/{id:guid}/documents", UploadAsync)
            .WithMetadata(new RequestSizeLimitAttribute(ClaimDocument.LargestBytes)).RequireRateLimiting(RateLimits.Uploads);
        clinic.MapPost("/{id:guid}/documents/{documentId:guid}/scan", async Task<Results<Ok<ScanResponse>, NotFound>> (Guid id, Guid documentId,
            IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            await service.ScanDocumentAsync(actors.Current!, id, documentId, cancel) is { } scan
                ? TypedResults.Ok(new ScanResponse(scan))
                : TypedResults.NotFound()).RequireRateLimiting(RateLimits.Uploads);
        clinic.MapDelete("/{id:guid}/documents/{documentId:guid}", async (Guid id, Guid documentId, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            Done(await service.RemoveDocumentAsync(actors.Current!, id, documentId, cancel)));

        money.MapGet("/{id:guid}/money", async Task<Results<Ok<ClaimMoneyResponse>, NotFound>> (Guid id, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            await service.GetMoneyAsync(actors.Current!, id, cancel) is not { } m ? TypedResults.NotFound() : TypedResults.Ok(new ClaimMoneyResponse(m.Id, m.Partner, m.MemberNumber, m.ServiceDate, m.State, m.Version,
                Money.Write(m.Total), m.IsAccepted, [.. m.Decisions.Select(d => new ClaimMoneyDecisionResponse(d.Number, d.Outcome, Money.Write(d.Submitted), Money.Write(d.Allowed), Money.Write(d.MemberPays), Money.Write(d.InsurerPays), d.At))],
                [.. m.Payments.Select(p => new ClaimPaymentResponse(p.IsReversal, Money.Write(p.Amount), p.Reference, p.CompletedAt))])));
        money.MapPost("/{id:guid}/accept", async (Guid id, VersionOnlyRequest request, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            Done(await service.AcceptAsync(actors.Current!, id, request.Version, cancel)));

        var review = endpoints.MapGroup("/api/v1/claims").RequireAuthorization(Policies.ClaimsReviewer);
        review.MapPost("/{id:guid}/take", async (Guid id, VersionOnlyRequest request, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            Done(await service.TakeAsync(actors.Current!, id, request.Version, cancel)));
        review.MapPost("/{id:guid}/ask", async (Guid id, MessageRequest request, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            Done(await service.AskForInformationAsync(actors.Current!, id, request.Version, request.Message, cancel)));
        review.MapPost("/{id:guid}/decisions", DecideAsync);
        review.MapPost("/{id:guid}/confirm", async (Guid id, ConfirmRequest request, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            Done(await service.ConfirmAsync(actors.Current!, id, request.Version, request.Agreed, request.Note, cancel)));
        endpoints.MapPost("/api/v1/claims/{id:guid}/release", async (Guid id, VersionOnlyRequest request, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            Done(await service.ReleaseAsync(actors.Current!, id, request.Version, cancel))).RequireAuthorization(Policies.InsurerStaff);

        var notices = endpoints.MapGroup("/api/v1/notices").RequireAuthorization(Policies.InsurerOrClaimMoney);
        notices.MapGet("/", async (IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.ListNoticesAsync(actors.Current!, cancel)));
        notices.MapPost("/{id:guid}/read", async (Guid id, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
            Done(await service.ReadNoticeAsync(actors.Current!, id, cancel)));
    }

    private static async Task<Results<Created<ClaimDocumentView>, NotFound, ProblemHttpResult>> UploadAsync(Guid id,
        [FromQuery, Required, StringLength(255)] string name, HttpRequest request, IActorAccessor actors, IClaimService service, CancellationToken cancel)
    {
        if (await Uploads.ReadAsync(request, cancel) is not { } content)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status413PayloadTooLarge);
        }

        return await service.AddDocumentAsync(actors.Current!, id, name, content, cancel) is { } document
            ? TypedResults.Created((string?)null, document)
            : TypedResults.NotFound();
    }

    private static async Task<Results<FileContentHttpResult, NotFound>> OpenAsync(
        Guid id, Guid documentId, IActorAccessor actors, IClaimService service, CancellationToken cancel) =>
        // Always a download, never shown inside our own pages, so a hostile file cannot act as our site.
        await service.OpenDocumentAsync(actors.Current!, id, documentId, cancel) is { } document
            ? TypedResults.File(document.Bytes, document.ContentType, document.FileName)
            : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DecideAsync(
        Guid id, DecisionRequest request, IActorAccessor actors, IClaimService service, CancellationToken cancel)
    {
        if (request.Lines.DistinctBy(l => l.LineId).Count() != request.Lines.Count)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest);
        }

        return await service.DecideAsync(actors.Current!, id, request.Version,
            request.Lines.ToDictionary(l => l.LineId, l => Money.Read(l.Allowed)), request.Reason, request.Note, cancel)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }

    private static ClaimResponse Describe(ClaimView c) => new(c.Id, c.Partner, c.MemberNumber, c.PlanName, c.ServiceDate, c.State, c.Version, c.IsMine,
        Naira.Currency, c.LimitLeft is { } left ? Money.Write(left) : null,
        [.. c.Revisions.Select(r => new ClaimRevisionResponse(r.Number, r.Note, Money.Write(r.Total), r.SubmittedAt,
            [.. r.Lines.Select(l => new ClaimLineResponse(l.Id, l.ServiceCode, l.Description, l.Quantity, Money.Write(l.UnitPrice), Money.Write(l.Amount),
                l.Finding, l.Most is { } most ? Money.Write(most) : null, l.Suggested is { } suggested ? Money.Write(suggested) : null,
                BenefitRoomResponse.From(l.Benefit), l.Eye, l.Part, l.AuthorizationId))]))],
        c.Documents,
        [.. c.Decisions.Select(d => new ClaimDecisionResponse(d.Round, d.Outcome, d.Reason, d.Note, Money.Write(d.Submitted),
            Money.Write(d.Allowed), Money.Write(d.MemberPays), Money.Write(d.InsurerPays), d.DecidedAt,
            d.NeedsSecondApproval, d.SecondReviewerAgreed, d.SecondReviewerNote, d.ByMe))],
        c.History, c.IsAccepted, [.. c.Payments.Select(p => new ClaimPaymentResponse(p.IsReversal, Money.Write(p.Amount), p.Reference, p.CompletedAt))], c.Authorization, c.VisitId);

    private static Results<NoContent, NotFound> Done(bool done) => done ? TypedResults.NoContent() : TypedResults.NotFound();
}
