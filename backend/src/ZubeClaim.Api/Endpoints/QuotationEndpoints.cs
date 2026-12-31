using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Coverage;
using ZubeClaim.Application.Security;
using ZubeClaim.Application.Visits;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Visits;

namespace ZubeClaim.Api.Endpoints;

/// <summary>Other: the second choice, or nothing.</summary>
public sealed record NewQuotationRequest(int Version, [property: MaxLength(VisitLine.Most)] IReadOnlyList<VisitLineRequest>? Other);
public sealed record ChooseQuotationRequest([property: Range(1, 2)] int Option);

public sealed record QuotedLineResponse(string Description, int Quantity, string Amount, EyeSide Eye, CoverageReason Finding, string Allowed, string InsurerPays, string PatientPays)
{
    public static QuotedLineResponse From(QuotedLineView l) => new(l.Description, l.Quantity, Money.Write(l.Amount), l.Eye, l.Finding, Money.Write(l.Allowed), Money.Write(l.InsurerPays), Money.Write(l.Amount - l.InsurerPays));
}

public sealed record QuotedOptionResponse(int Number, string Total, string PatientPays, string InsurerPays, string? PatientPaysIfAgreed, IReadOnlyList<QuotedLineResponse> Lines)
{
    public static QuotedOptionResponse From(QuotedOptionView o) =>
        new(o.Number, Money.Write(o.Total), Money.Write(o.PatientPays), Money.Write(o.InsurerPays), o.PatientPaysIfAgreed is { } less ? Money.Write(less) : null, [.. o.Lines.Select(QuotedLineResponse.From)]);
}

public sealed record QuotationResponse(Guid Id, DateTimeOffset CreatedAt, DateTimeOffset ValidUntil, bool IsCurrent, int? ChosenOption, DateTimeOffset? ChosenAt, bool IsOutdated,
    IReadOnlyList<QuotedOptionResponse> Options);

/// <summary>Estimates for the patient, and "Is this claim complete?". Both only advise (ADR-041).</summary>
public sealed class QuotationEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        // The amounts show what is left of a benefit, so the front desk needs two-step sign-in here too.
        var desk = endpoints.MapGroup("/api/v1/visits/{id:guid}/quotations").RequireAuthorization(Policies.BenefitOverview);
        desk.MapGet("/", async Task<Results<Ok<List<QuotationResponse>>, NotFound>> (Guid id, IActorAccessor actors, IQuotationService service, CancellationToken cancel) =>
            await service.ListAsync(actors.Current!, id, cancel) is not { } found ? TypedResults.NotFound() : TypedResults.Ok(found.Select(q =>
                new QuotationResponse(q.Id, q.CreatedAt, q.ValidUntil, q.IsCurrent, q.ChosenOption, q.ChosenAt, q.IsOutdated, [.. q.Options.Select(QuotedOptionResponse.From)])).ToList()));
        desk.MapPost("/", async Task<Results<Created<CreatedResponse>, NotFound, ForbidHttpResult, StatusCodeHttpResult, ProblemHttpResult>> (
            Guid id, NewQuotationRequest request, IActorAccessor actors, IQuotationService service, CancellationToken cancel) =>
            await service.MakeAsync(actors.Current!, id, request.Version,
                request.Other is null ? null : [.. request.Other.Select(l => new NewVisitLine(l.ServiceCode, l.Quantity, Money.Read(l.UnitPrice), l.Eye))], cancel) switch
            {
                null => TypedResults.NotFound(),
                (EligibilityStatus.Answered, { } made) => TypedResults.Created((string?)null, new CreatedResponse(made)),
                (EligibilityStatus.Answered, null) => TypedResults.Problem("The patient has no cover here on this day, so there is nothing to estimate.", statusCode: StatusCodes.Status422UnprocessableEntity),
                (EligibilityStatus.NoContract, _) => TypedResults.Forbid(),
                _ => TypedResults.StatusCode(StatusCodes.Status429TooManyRequests),
            });
        desk.MapPost("/{quotationId:guid}/choose", async Task<Results<NoContent, NotFound>> (Guid id, Guid quotationId, ChooseQuotationRequest request, IActorAccessor actors, IQuotationService service, CancellationToken cancel) =>
            await service.ChooseAsync(actors.Current!, id, quotationId, request.Option, cancel) ? TypedResults.NoContent() : TypedResults.NotFound());

        endpoints.MapGet("/api/v1/claims/{id:guid}/readiness", async Task<Results<Ok<IReadOnlyList<ReadinessItem>>, NotFound>> (Guid id, IActorAccessor actors, IReadinessService service, CancellationToken cancel) =>
            await service.LookAsync(actors.Current!, id, cancel) is { } found ? TypedResults.Ok(found) : TypedResults.NotFound()).RequireAuthorization(Policies.InsuranceDesk);
    }
}
