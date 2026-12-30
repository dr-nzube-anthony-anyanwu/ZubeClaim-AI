using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Coverage;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Infrastructure.Coverage;

namespace ZubeClaim.Api.Endpoints;

// Money travels as text ("15000.00"). JSON numbers can lose kobo in some programs.
public sealed record NameRequest([property: Required, StringLength(120, MinimumLength = 2)] string Name);
public sealed record VersionRequest(
    DateOnly StartsOn, DateOnly EndsOn,
    [property: Required, RegularExpression(Money.Pattern)] string AnnualLimit);
public sealed record PlanServiceRequest(
    [property: Required, StringLength(30)] string Code,
    [property: Required, StringLength(200)] string Description,
    bool IsCovered,
    [property: Required, RegularExpression(Money.Pattern)] string Price,
    [property: Range(0, 100)] decimal MemberPercent,
    [property: Range(0, 730)] int WaitingDays,
    [property: RegularExpression(Money.Pattern)] string? MemberFixed = null,
    ServiceCategory Category = ServiceCategory.Other,
    Guid? BenefitId = null,
    bool NeedsAuthorization = false,
    GlassesPart Part = GlassesPart.None,
    bool AsksEye = false);
public sealed record PlanBenefitRequest(
    [property: Required, StringLength(30)] string Code,
    [property: Required, StringLength(80)] string Name,
    [property: RegularExpression(Money.Pattern)] string? AmountLimit,
    [property: Range(1, 100)] int? Times,
    [property: Range(1, 60)] int? EveryMonths,
    [property: StringLength(200)] string? Exclusions,
    BenefitCounting Counting = BenefitCounting.Pieces,
    [property: Range(1, 60)] int? MoneyMonths = null,
    Guid? LargerId = null,
    bool IsLarger = false,
    bool ContinuesEarlierUse = false,
    [property: MaxLength(20)] IReadOnlyList<string>? Continues = null);
public sealed record PublishRequest(bool AcceptRestarts = false);
public sealed record CopyVersionRequest(Guid FromVersionId);
public sealed record ContractRequest(Guid ProviderId, DateOnly StartsOn, DateOnly? EndsOn);
public sealed record EndRequest(DateOnly EndsOn);
public sealed record MemberRequest(
    [property: Required, StringLength(30)] string MemberNumber,
    [property: Required, StringLength(100)] string DisplayName,
    DateOnly DateOfBirth);
public sealed record EnrollmentRequest(Guid MemberId, Guid PlanVersionId, DateOnly StartsOn, DateOnly EndsOn);
public sealed record EligibilityRequest(
    Guid InsurerId,
    [property: Required, StringLength(30)] string MemberNumber,
    DateOnly DateOfBirth, DateOnly ServiceDate,
    [property: Required, StringLength(30)] string ServiceCode);

public sealed record CreatedResponse(Guid Id);
public sealed record PlanResponse(Guid Id, string Name, IReadOnlyList<PlanVersionResponse> Versions);
public sealed record PlanVersionResponse(Guid Id, int Number, PlanVersionStatus Status, DateOnly StartsOn, DateOnly EndsOn,
    string AnnualLimit, IReadOnlyList<PlanServiceResponse> Services, IReadOnlyList<PlanBenefitResponse> Benefits);
public sealed record PlanBenefitResponse(Guid Id, string Code, string Name, string? AmountLimit, int? Times, int? EveryMonths, string? Exclusions,
    BenefitCounting Counting, int? MoneyMonths, Guid? LargerId, bool IsLarger, DateOnly? CountsFrom, IReadOnlyList<string> Continues);
public sealed record PlanServiceResponse(
    Guid Id, string Code, string Description, bool IsCovered, string Price, decimal MemberPercent, int WaitingDays,
    string? MemberFixed, ServiceCategory Category, Guid? BenefitId, bool NeedsAuthorization, GlassesPart Part, bool AsksEye);
public sealed record EligibilityResponse(Guid CheckId, CoverageOutcome Outcome, CoverageReason Reason, string? PlanName,
    string? MemberShare, string Currency, DateTimeOffset ValidUntil, bool IsPartlyUsed, bool NeedsAuthorization);

public static class Money
{
    public const string Pattern = @"^\d{1,13}(\.\d{1,2})?$";

    public static decimal Read(string text) => decimal.Parse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    public static string Write(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}

public sealed record OverviewRequest(
    Guid InsurerId,
    [property: Required, StringLength(30)] string MemberNumber,
    DateOnly DateOfBirth, DateOnly ServiceDate);
public sealed record OverviewServiceResponse(string Code, string Description, ServiceCategory Category, CoverageOutcome Outcome, CoverageReason Reason,
    bool IsPartlyUsed, string? MemberShare, string? PriceLimit, decimal MemberPercent, string? MemberFixed, BenefitRoomResponse? Benefit, string? Exclusions, bool NeedsAuthorization,
    GlassesPart Part, bool AsksEye);
public sealed record OverviewResponse(Guid CheckId, CoverageOutcome Outcome, CoverageReason Reason, string? PlanName, string? YearlyLimit, string? YearlyLeft,
    string Currency, DateTimeOffset ValidUntil, IReadOnlyList<OverviewServiceResponse> Services);

public sealed class CoverageEndpoints(IOptions<OverviewOptions> overview) : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var read = endpoints.MapGroup("/api/v1").RequireAuthorization(Policies.InsurerStaff);
        read.MapGet("/plans", async (IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            TypedResults.Ok((await service.ListPlansAsync(actors.Current!, cancel)).Select(Describe)));
        read.MapGet("/enrollments", async (IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.ListEnrollmentsAsync(actors.Current!, cancel)));

        var manage = endpoints.MapGroup("/api/v1").RequireAuthorization(Policies.InsurerAdministrator);
        manage.MapPost("/plans", async (NameRequest request, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Created(await service.CreatePlanAsync(actors.Current!, request.Name, cancel)));
        manage.MapPost("/plans/{id:guid}/versions", async (Guid id, VersionRequest request, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Created(await service.AddVersionAsync(actors.Current!, id, request.StartsOn, request.EndsOn, Money.Read(request.AnnualLimit), cancel)));
        manage.MapPost("/plan-versions/{id:guid}/services", async (Guid id, PlanServiceRequest request, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Created(await service.AddServiceAsync(actors.Current!, id, new NewPlanService(request.Code, request.Description,
                request.IsCovered, Money.Read(request.Price), request.MemberPercent, request.WaitingDays,
                request.MemberFixed is { } share ? Money.Read(share) : null, request.Category, request.BenefitId, request.NeedsAuthorization, request.Part, request.AsksEye), cancel)));
        manage.MapPost("/plan-versions/{id:guid}/benefits", async (Guid id, PlanBenefitRequest request, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Created(await service.AddBenefitAsync(actors.Current!, id, new NewPlanBenefit(request.Code, request.Name,
                request.AmountLimit is { } limit ? Money.Read(limit) : null, request.Times, request.EveryMonths, request.Exclusions,
                request.Counting, request.MoneyMonths, request.LargerId, request.IsLarger, request.ContinuesEarlierUse, request.Continues ?? []), cancel)));
        manage.MapDelete("/plan-versions/{id:guid}/benefits/{benefitId:guid}", async (Guid id, Guid benefitId, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Done(await service.RemoveBenefitAsync(actors.Current!, id, benefitId, cancel)));
        manage.MapPost("/plan-versions/{id:guid}/copy", async (Guid id, CopyVersionRequest request, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Done(await service.CopyVersionAsync(actors.Current!, id, request.FromVersionId, cancel)));
        manage.MapDelete("/plan-versions/{id:guid}/services/{serviceId:guid}", async (Guid id, Guid serviceId, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Done(await service.RemoveServiceAsync(actors.Current!, id, serviceId, cancel)));
        manage.MapGet("/plan-versions/{id:guid}/restarts", async Task<Results<Ok<IReadOnlyList<string>>, NotFound>> (Guid id, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            await service.ListForgottenAsync(actors.Current!, id, cancel) is { } forgotten ? TypedResults.Ok(forgotten) : TypedResults.NotFound());
        manage.MapPost("/plan-versions/{id:guid}/publish", async (Guid id, PublishRequest request, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Done(await service.PublishAsync(actors.Current!, id, request.AcceptRestarts, cancel)));
        manage.MapGet("/providers", async (IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.ListProvidersAsync(actors.Current!, cancel)));
        manage.MapPost("/contracts", async (ContractRequest request, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Created(await service.CreateContractAsync(actors.Current!, request.ProviderId, request.StartsOn, request.EndsOn, cancel)));
        manage.MapPatch("/contracts/{id:guid}", async (Guid id, EndRequest request, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Done(await service.EndContractAsync(actors.Current!, id, request.EndsOn, cancel)));
        manage.MapPost("/insured-members", async (MemberRequest request, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Created(await service.AddMemberAsync(actors.Current!, request.MemberNumber, request.DisplayName, request.DateOfBirth, cancel)));
        manage.MapPost("/enrollments", async (EnrollmentRequest request, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Created(await service.EnrollAsync(actors.Current!, request.MemberId, request.PlanVersionId, request.StartsOn, request.EndsOn, cancel)));
        manage.MapPatch("/enrollments/{id:guid}", async (Guid id, EndRequest request, IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            Done(await service.EndEnrollmentAsync(actors.Current!, id, request.EndsOn, cancel)));

        endpoints.MapGet("/api/v1/contracts", async (IActorAccessor actors, ICoverageService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.ListContractsAsync(actors.Current!, cancel))).RequireAuthorization(Policies.InsurerOrProviderStaff);

        var provider = endpoints.MapGroup("/api/v1/eligibility").RequireAuthorization(Policies.ProviderStaff);
        provider.MapGet("/insurers", async (IActorAccessor actors, IEligibilityService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.ListInsurersAsync(actors.Current!, cancel)));
        provider.MapPost("/checks", CheckAsync);
        provider.MapPost("/benefits", OverviewAsync).RequireAuthorization(Policies.BenefitOverview);
    }

    private async Task<Results<Ok<OverviewResponse>, NotFound, StatusCodeHttpResult>> OverviewAsync(
        OverviewRequest request, IActorAccessor actors, IEligibilityService service, CancellationToken cancel)
    {
        if (!overview.Value.Enabled)
        {
            return TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        var result = await service.OverviewAsync(actors.Current!, new OverviewQuestion(
            request.InsurerId, request.MemberNumber, request.DateOfBirth, request.ServiceDate), cancel);
        return result switch
        {
            { Status: EligibilityStatus.Answered, Answer: { } a } => TypedResults.Ok(new OverviewResponse(a.CheckId, a.Outcome, a.Reason, a.PlanName,
                Text(a.YearlyLimit), Text(a.YearlyLeft), Naira.Currency, a.ValidUntil, [.. a.Services.Select(s => new OverviewServiceResponse(
                    s.Code, s.Description, s.Category, s.Decision.Outcome, s.Decision.Reason, s.Decision.IsPartlyUsed, Text(s.Decision.MemberShare),
                    // What the plan does not cover needs no price.
                    s.Decision.Reason is CoverageReason.ServiceNotCovered ? null : Money.Write(s.PriceLimit), s.MemberPercent, Text(s.MemberFixed),
                    BenefitRoomResponse.From(s.Benefit), s.Exclusions, s.NeedsAuthorization,
                    s.Part, s.AsksEye))])),
            { Status: EligibilityStatus.NoContract } => TypedResults.NotFound(),
            _ => TypedResults.StatusCode(StatusCodes.Status429TooManyRequests),
        };
    }

    private static string? Text(decimal? amount) => amount is { } value ? Money.Write(value) : null;

    private static async Task<Results<Ok<EligibilityResponse>, NotFound, StatusCodeHttpResult>> CheckAsync(
        EligibilityRequest request, IActorAccessor actors, IEligibilityService service, CancellationToken cancel)
    {
        var result = await service.CheckAsync(actors.Current!, new EligibilityQuestion(
            request.InsurerId, request.MemberNumber, request.DateOfBirth, request.ServiceDate, request.ServiceCode), cancel);
        return result.Status switch
        {
            EligibilityStatus.Answered => TypedResults.Ok(new EligibilityResponse(result.Answer!.CheckId, result.Answer.Outcome,
                result.Answer.Reason, result.Answer.PlanName,
                result.Answer.MemberShare is { } share ? Money.Write(share) : null, Naira.Currency, result.Answer.ValidUntil, result.Answer.IsPartlyUsed, result.Answer.NeedsAuthorization)),
            EligibilityStatus.NoContract => TypedResults.NotFound(),
            _ => TypedResults.StatusCode(StatusCodes.Status429TooManyRequests),
        };
    }

    private static PlanResponse Describe(PlanView plan) => new(plan.Id, plan.Name,
        [.. plan.Versions.Select(v => new PlanVersionResponse(v.Id, v.Number, v.Status, v.StartsOn, v.EndsOn, Money.Write(v.AnnualLimit),
            [.. v.Services.Select(s => new PlanServiceResponse(
                s.Id, s.Code, s.Description, s.IsCovered, Money.Write(s.Price), s.MemberPercent, s.WaitingDays,
                s.MemberFixed is { } share ? Money.Write(share) : null, s.Category, s.BenefitId, s.NeedsAuthorization, s.Part, s.AsksEye))],
            [.. v.Benefits.Select(b => new PlanBenefitResponse(b.Id, b.Code, b.Name, b.AmountLimit is { } limit ? Money.Write(limit) : null, b.Times, b.EveryMonths, b.Exclusions,
                b.Counting, b.MoneyMonths, b.LargerId, b.IsLarger, b.CountsFrom, b.Continues))]))]);

    private static Results<Created<CreatedResponse>, NotFound> Created(Guid? id) =>
        id is { } value ? TypedResults.Created((string?)null, new CreatedResponse(value)) : TypedResults.NotFound();

    private static Results<NoContent, NotFound> Done(bool done) => done ? TypedResults.NoContent() : TypedResults.NotFound();
}
