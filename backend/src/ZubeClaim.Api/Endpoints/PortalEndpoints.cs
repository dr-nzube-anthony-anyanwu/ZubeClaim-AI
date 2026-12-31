using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Portals;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Api.Endpoints;

public sealed record MyCoverageResponse(Guid EnrollmentId, string Insurer, string MemberNumber, string MemberName, string PlanName,
    DateOnly StartsOn, DateOnly EndsOn, string AnnualLimit, string Used, string Held, IReadOnlyList<MyServiceResponse> Services,
    IReadOnlyList<MyBenefitResponse> Benefits);
public sealed record MyBenefitResponse(string Name, string? AmountLimit, string? AmountLeft, int? Times, int? EveryMonths, int? UnitsLeft,
    DateOnly? FreeAgainOn, string? Exclusions, BenefitCounting Counting, int? MoneyMonths, bool IsLarger, int? FramesLeft, int? LensesLeft, string? Larger);
public sealed record MyServiceResponse(string Description, bool IsCovered, decimal MemberPercent, int WaitingDays, string? MemberFixed,
    ServiceCategory Category, string? Benefit, string? AmountLimit, int? Times, int? EveryMonths, string? Exclusions, bool NeedsAuthorization,
    BenefitCounting? Counting, int? MoneyMonths);
public sealed record MyAuthorizationLineResponse(string Description, int Quantity, int? Units, string? Allowed, string? MemberPays, EyeSide Eye);
public sealed record MyQuotationResponse(Guid Id, string Clinic, string Insurer, DateOnly ServiceDate, DateTimeOffset MadeAt, DateTimeOffset ValidUntil, bool IsCurrent, int? ChosenOption,
    IReadOnlyList<QuotedOptionResponse> Options);
public sealed record MyAuthorizationResponse(Guid Id, string Clinic, string Insurer, DateOnly TreatmentDate, AuthorizationState State, string? Code, DateOnly? ValidUntil,
    string? Note, bool IsUsed, bool IsOver, DateTimeOffset RequestedAt, IReadOnlyList<MyAuthorizationLineResponse> Lines);
public sealed record MyClaimSummaryResponse(Guid Id, string Clinic, string Insurer, string PlanName, DateOnly ServiceDate, ClaimState State,
    int Version, string Total, bool ClinicAccepted, bool MayAppeal);
public sealed record MyClaimLineResponse(string Description, int Quantity, string Amount, EyeSide Eye);
public sealed record MyDecisionResponse(int Number, ClaimState Outcome, DecisionReason Reason, string? Note, string Submitted,
    string Allowed, string MemberPays, string InsurerPays, DateTimeOffset At);
public sealed record MyPaymentResponse(bool IsReversal, string Amount, DateTimeOffset At);
public sealed record MyClaimResponse(MyClaimSummaryResponse Claim, IReadOnlyList<MyClaimLineResponse> Lines,
    IReadOnlyList<MyDecisionResponse> Decisions, IReadOnlyList<MyPaymentResponse> Payments, IReadOnlyList<MyStepView> Steps);
public sealed record DashboardTileResponse(DashboardKey Key, bool ForMe, int Count, string? Amount);
public sealed record StatusRequest(OrganizationStatus Status);

public sealed class PortalEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var my = endpoints.MapGroup("/api/v1/my").RequireAuthorization(Policies.OwnRecords);
        MapRecords(my);
        my.MapGet("/children", async (IActorAccessor actors, IMemberPortal portal, CancellationToken cancel) =>
            TypedResults.Ok(await portal.ListChildrenAsync(actors.Current!, cancel)));
        // The same pages about a child. A child that is not, or no longer, this person's looks like one that does not exist.
        MapRecords(my.MapGroup("/children/{childId:guid}").AddEndpointFilter(async (context, next) =>
        {
            var services = context.HttpContext.RequestServices;
            var children = await services.GetRequiredService<IMemberPortal>().ListChildrenAsync(
                services.GetRequiredService<IActorAccessor>().Current!, context.HttpContext.RequestAborted);
            return Child(context.HttpContext) is { } id && children.Any(c => c.Id == id) ? await next(context) : TypedResults.NotFound();
        }));

        endpoints.MapGet("/api/v1/dashboard", async (IActorAccessor actors, IInsightService insight, CancellationToken cancel) =>
            TypedResults.Ok((await insight.GetDashboardAsync(actors.Current!, cancel)).Select(t =>
                new DashboardTileResponse(t.Key, t.ForMe, t.Count, t.Amount is { } amount ? Money.Write(amount) : null))))
            .RequireAuthorization(Policies.InsurerOrProviderStaff);
        endpoints.MapGet("/api/v1/audit", async ([FromQuery] DateTimeOffset? before, [FromQuery, StringLength(20)] string? area,
            IActorAccessor actors, IInsightService insight, CancellationToken cancel) =>
            TypedResults.Ok(await insight.ListAuditAsync(actors.Current!, before, area, cancel))).RequireAuthorization(Policies.AuditReaders);

        var platform = endpoints.MapGroup("/api/v1/platform").RequireAuthorization(Policies.PlatformOperator);
        platform.MapGet("/", async (IActorAccessor actors, IPlatformService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.GetAsync(actors.Current!, cancel)));
        platform.MapPost("/organizations/{id:guid}/status", async Task<Results<NoContent, NotFound>> (Guid id, StatusRequest request,
            IActorAccessor actors, IPlatformService service, CancellationToken cancel) =>
            await service.SetStatusAsync(actors.Current!, id, request.Status, cancel) ? TypedResults.NoContent() : TypedResults.NotFound());
        platform.MapPost("/organizations/{id:guid}/reset-administrator", async (Guid id, IActorAccessor actors, IPlatformService service, CancellationToken cancel) =>
            await service.ResetOnlyAdministratorAsync(actors.Current!, id, cancel)
                ? TypedResults.NoContent()
                : throw new DomainRuleException("This works only for an active organization with exactly one administrator who belongs nowhere else."))
            .RequireRateLimiting(RateLimits.Credentials);
    }

    private static void MapRecords(RouteGroupBuilder my)
    {
        my.MapGet("/coverage", async (HttpContext http, IActorAccessor actors, IMemberPortal portal, CancellationToken cancel) =>
            TypedResults.Ok((await portal.ListCoverageAsync(actors.Current!, Child(http), cancel)).Select(c => new MyCoverageResponse(c.EnrollmentId, c.Insurer,
                c.MemberNumber, c.MemberName, c.PlanName, c.StartsOn, c.EndsOn, Money.Write(c.AnnualLimit), Money.Write(c.Used), Money.Write(c.Held), [.. c.Services.Select(s => new MyServiceResponse(s.Description,
                    s.IsCovered, s.MemberPercent, s.WaitingDays, s.MemberFixed is { } share ? Money.Write(share) : null, s.Category, s.Benefit,
                    s.AmountLimit is { } limit ? Money.Write(limit) : null, s.Times, s.EveryMonths, s.Exclusions, s.NeedsAuthorization, s.Counting, s.MoneyMonths))],
                [.. c.Benefits.Select(b => new MyBenefitResponse(b.Name, b.AmountLimit is { } most ? Money.Write(most) : null,
                    b.AmountLeft is { } left ? Money.Write(left) : null, b.Times, b.EveryMonths, b.UnitsLeft, b.FreeAgainOn, b.Exclusions,
                    b.Counting, b.MoneyMonths, b.IsLarger, b.FramesLeft, b.LensesLeft, b.Larger))]))));
        my.MapGet("/cover-checks", async (HttpContext http, IActorAccessor actors, IMemberPortal portal, CancellationToken cancel) =>
            TypedResults.Ok(await portal.ListChecksAsync(actors.Current!, Child(http), cancel)));
        my.MapGet("/authorizations", async (HttpContext http, IActorAccessor actors, IMemberPortal portal, CancellationToken cancel) =>
            TypedResults.Ok((await portal.ListAuthorizationsAsync(actors.Current!, Child(http), cancel)).Select(a => new MyAuthorizationResponse(a.Id, a.Clinic, a.Insurer, a.TreatmentDate, a.State,
                a.Code, a.ValidUntil, a.Note, a.IsUsed, a.IsOver, a.RequestedAt, [.. a.Lines.Select(l => new MyAuthorizationLineResponse(l.Description, l.Quantity, l.Units,
                    l.Allowed is { } allowed ? Money.Write(allowed) : null, l.MemberPays is { } share ? Money.Write(share) : null, l.Eye))]))));
        my.MapGet("/quotations", async (HttpContext http, IActorAccessor actors, IMemberPortal portal, CancellationToken cancel) =>
            TypedResults.Ok((await portal.ListQuotationsAsync(actors.Current!, Child(http), cancel)).Select(q => new MyQuotationResponse(q.Id, q.Clinic, q.Insurer, q.ServiceDate, q.MadeAt, q.ValidUntil, q.IsCurrent,
                q.ChosenOption, [.. q.Options.Select(QuotedOptionResponse.From)]))));
        my.MapGet("/claims", async (HttpContext http, IActorAccessor actors, IMemberPortal portal, CancellationToken cancel) =>
            TypedResults.Ok((await portal.ListClaimsAsync(actors.Current!, Child(http), cancel)).Select(Describe)));
        my.MapGet("/claims/{id:guid}", async Task<Results<Ok<MyClaimResponse>, NotFound>> (Guid id, HttpContext http, IActorAccessor actors, IMemberPortal portal, CancellationToken cancel) =>
            await portal.GetClaimAsync(actors.Current!, Child(http), id, cancel) is not { } c ? TypedResults.NotFound() : TypedResults.Ok(new MyClaimResponse(Describe(c.Claim),
                [.. c.Lines.Select(l => new MyClaimLineResponse(l.Description, l.Quantity, Money.Write(l.Amount), l.Eye))],
                [.. c.Decisions.Select(d => new MyDecisionResponse(d.Number, d.Outcome, d.Reason, d.Note, Money.Write(d.Submitted),
                    Money.Write(d.Allowed), Money.Write(d.MemberPays), Money.Write(d.InsurerPays), d.At))],
                [.. c.Payments.Select(p => new MyPaymentResponse(p.IsReversal, Money.Write(p.Amount), p.At))], c.Steps)));
        my.MapPost("/claims/{id:guid}/appeal", async Task<Results<NoContent, NotFound>> (Guid id, MessageRequest request, HttpContext http, IActorAccessor actors, IMemberPortal portal, CancellationToken cancel) =>
            await portal.AppealAsync(actors.Current!, Child(http), id, request.Version, request.Message, cancel) ? TypedResults.NoContent() : TypedResults.NotFound());
    }

    private static Guid? Child(HttpContext http) => http.GetRouteValue("childId") is string id ? Guid.Parse(id) : null;

    private static MyClaimSummaryResponse Describe(MyClaimSummary c) => new(c.Id, c.Clinic, c.Insurer, c.PlanName, c.ServiceDate, c.State,
        c.Version, Money.Write(c.Total), c.ClinicAccepted, ClaimSteps.MemberMayAppeal(c.State));
}
