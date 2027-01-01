using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Receipts;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Receipts;

namespace ZubeClaim.Api.Endpoints;

public sealed record ReceivedPartRequest(Guid ClaimId, [property: Required, RegularExpression(Money.Pattern)] string Amount);

/// <summary>IsAnother: the person looked, and it is not the money that was noted before.</summary>
public sealed record ReceivedRequest(Guid InsurerId, [property: Required, RegularExpression(Money.Pattern)] string Amount, DateOnly ArrivedOn, [property: Required] ReceivedWay? Way,
    [property: StringLength(60)] string? Reference, [property: Required, MaxLength(ReceivedPayment.MostClaims)] IReadOnlyList<ReceivedPartRequest> Claims, bool IsAnother);
public sealed record TakeBackRequest([property: Required, StringLength(300)] string Reason);

public sealed record MoneyAgeResponse(MoneyAge Age, int Claims, string Amount);
public sealed record MoneyPartResponse(MoneyPart Part, int Claims, string Amount, IReadOnlyList<MoneyAgeResponse> Ages);
public sealed record MoneyDifferenceSumResponse(MoneyDifferenceKind Kind, int Claims, string Amount);
public sealed record RefusalResponse(string Insurer, DecisionReason Reason, int Claims, string NotPaid);
public sealed record MoneyOverviewResponse(IReadOnlyList<MoneyPartResponse> Parts, IReadOnlyList<MoneyDifferenceSumResponse> Differences, IReadOnlyList<RefusalResponse> Refusals,
    IReadOnlyList<AnswerTimeView> AnswerTimes);

public sealed record MoneyDifferenceResponse(MoneyDifferenceKind Kind, string Amount, DateOnly Since);
public sealed record MoneyClaimResponse(Guid ClaimId, Guid InsurerId, string Insurer, string MemberNumber, DateOnly ServiceDate, ClaimState State, MoneyPart? Part, MoneyAge Age, DateOnly SentOn,
    string Billed, string Agreed, string Arrived, string Open, MoneyDifferenceResponse? Difference);

public sealed record ReceivedPartResponse(Guid ClaimId, string MemberNumber, string Amount);
public sealed record ReceivedResponse(Guid Id, string Insurer, string Amount, DateOnly ArrivedOn, ReceivedWay Way, string? Reference, string NotedBy, DateTimeOffset NotedAt, string NotMatched,
    TakenBackView? TakenBack, IReadOnlyList<ReceivedPartResponse> Claims);

/// <summary>Money for clinics (ADR-043). "Received" is always the clinic's own note, and never a payment.</summary>
public sealed class ClinicMoneyEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var money = endpoints.MapGroup("/api/v1/clinic-money").RequireAuthorization(Policies.ClinicMoney);
        money.MapGet("/", async (IActorAccessor actors, IClinicMoneyService service, CancellationToken cancel) =>
        {
            var found = await service.OverviewAsync(actors.Current!, cancel);
            return TypedResults.Ok(new MoneyOverviewResponse(
                [.. found.Parts.Select(p => new MoneyPartResponse(p.Part, p.Claims, Money.Write(p.Amount), [.. p.Ages.Select(a => new MoneyAgeResponse(a.Age, a.Claims, Money.Write(a.Amount)))]))],
                [.. found.Differences.Select(d => new MoneyDifferenceSumResponse(d.Kind, d.Claims, Money.Write(d.Amount)))],
                [.. found.Refusals.Select(r => new RefusalResponse(r.Insurer, r.Reason, r.Claims, Money.Write(r.NotPaid)))], found.AnswerTimes));
        });
        money.MapGet("/claims", async (IActorAccessor actors, IClinicMoneyService service, CancellationToken cancel) =>
            TypedResults.Ok((await service.ClaimsAsync(actors.Current!, cancel)).Select(c => new MoneyClaimResponse(c.ClaimId, c.InsurerId, c.Insurer, c.MemberNumber, c.ServiceDate, c.State, c.Part, c.Age, c.SentOn,
                Money.Write(c.Billed), Money.Write(c.Agreed), Money.Write(c.Arrived), Money.Write(c.Open), c.Difference is { } d ? new MoneyDifferenceResponse(d.Kind, Money.Write(d.Amount), d.Since) : null)).ToList()));
        money.MapGet("/received", async (IActorAccessor actors, IClinicMoneyService service, CancellationToken cancel) =>
            TypedResults.Ok((await service.ReceivedAsync(actors.Current!, cancel)).Select(r => new ReceivedResponse(r.Id, r.Insurer, Money.Write(r.Amount), r.ArrivedOn, r.Way, r.Reference, r.NotedBy, r.NotedAt,
                Money.Write(r.NotMatched), r.TakenBack, [.. r.Parts.Select(p => new ReceivedPartResponse(p.ClaimId, p.MemberNumber, Money.Write(p.Amount)))])).ToList()));
        money.MapPost("/received", async (ReceivedRequest request, [FromHeader(Name = "Idempotency-Key")] Guid key, IActorAccessor actors, IClinicMoneyService service, CancellationToken cancel) =>
            TypedResults.Created((string?)null, new CreatedResponse(await service.NoteAsync(actors.Current!, request.InsurerId, key,
                new ReceivedFacts(Money.Read(request.Amount), request.ArrivedOn, request.Way!.Value, request.Reference), [.. request.Claims.Select(c => (c.ClaimId, Money.Read(c.Amount)))], request.IsAnother, cancel))));
        money.MapPost("/received/{id:guid}/take-back", async Task<Results<NoContent, NotFound>> (Guid id, TakeBackRequest request, IActorAccessor actors, IClinicMoneyService service, CancellationToken cancel) =>
            await service.TakeBackAsync(actors.Current!, id, request.Reason, cancel) ? TypedResults.NoContent() : TypedResults.NotFound());
    }
}
