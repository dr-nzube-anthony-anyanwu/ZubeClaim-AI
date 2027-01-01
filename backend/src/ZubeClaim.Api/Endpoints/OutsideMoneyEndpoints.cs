using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Receipts;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Outside;
using ZubeClaim.Domain.Receipts;

namespace ZubeClaim.Api.Endpoints;

public sealed record OutsideBillRequest(Guid RecordId, [property: Required, RegularExpression(Money.Pattern)] string Amount, DateOnly SentOn);
public sealed record OutsidePartRequest(Guid BillId, [property: Required, RegularExpression(Money.Pattern)] string Amount);
public sealed record OutsideMoneyRequest(Guid InsurerId, [property: Required, RegularExpression(Money.Pattern)] string Amount, DateOnly ArrivedOn, [property: Required] ReceivedWay? Way,
    [property: StringLength(60)] string? Reference, [property: Required, MaxLength(ReceivedPayment.MostClaims)] IReadOnlyList<OutsidePartRequest> Bills, bool IsAnother);

public sealed record OutsideAgeResponse(MoneyAge Age, int Bills, string Amount);
public sealed record OutsideDifferenceSumResponse(MoneyDifferenceKind Kind, int Bills, string Amount);
public sealed record OutsideMoneyOverviewResponse(int Bills, string Amount, IReadOnlyList<OutsideAgeResponse> Ages, int NotBilled, IReadOnlyList<OutsideDifferenceSumResponse> Differences,
    IReadOnlyList<OutsideRefusalView> Refusals, IReadOnlyList<OutsideTimeView> AnswerTimes);
public sealed record OutsideBilledResponse(Guid BillId, string Amount, DateOnly SentOn, MoneyAge Age, string Expected, string Arrived, string Open, MoneyDifferenceResponse? Difference);
public sealed record OutsideMoneyResponse(Guid RecordId, Guid InsurerId, string Insurer, string PatientNumber, DateOnly ServiceDate, OutsideState State, string Named, OutsideBilledResponse? Bill);
public sealed record OutsideBillResponse(Guid Id, string Insurer, string PatientNumber, string Amount, DateOnly SentOn, string NotedBy, DateTimeOffset NotedAt, TakenBackView? TakenBack);
public sealed record OutsidePartResponse(Guid BillId, string PatientNumber, string Amount);
public sealed record OutsidePaymentResponse(Guid Id, string Insurer, string Amount, DateOnly ArrivedOn, ReceivedWay Way, string? Reference, string NotedBy, DateTimeOffset NotedAt, string NotMatched,
    TakenBackView? TakenBack, IReadOnlyList<OutsidePartResponse> Bills);

/// <summary>Money from insurers outside ZubeClaim (ADR-043). Everything here is the clinic's own note, and nobody outside is contacted.</summary>
public sealed class OutsideMoneyEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var money = endpoints.MapGroup("/api/v1/clinic-money/outside").RequireAuthorization(Policies.ClinicMoney);
        money.MapGet("/", async (IActorAccessor actors, IOutsideMoneyService service, CancellationToken cancel) =>
        {
            var found = await service.OverviewAsync(actors.Current!, cancel);
            return TypedResults.Ok(new OutsideMoneyOverviewResponse(found.Bills, Money.Write(found.Amount), [.. found.Ages.Select(a => new OutsideAgeResponse(a.Age, a.Bills, Money.Write(a.Amount)))], found.NotBilled,
                [.. found.Differences.Select(d => new OutsideDifferenceSumResponse(d.Kind, d.Bills, Money.Write(d.Amount)))], found.Refusals, found.AnswerTimes));
        });
        money.MapGet("/records", async (IActorAccessor actors, IOutsideMoneyService service, CancellationToken cancel) =>
            TypedResults.Ok((await service.ListAsync(actors.Current!, cancel)).Select(r => new OutsideMoneyResponse(r.RecordId, r.InsurerId, r.Insurer, r.PatientNumber, r.ServiceDate, r.State, Money.Write(r.Named),
                r.Bill is { } b ? new OutsideBilledResponse(b.BillId, Money.Write(b.Amount), b.SentOn, b.Age, Money.Write(b.Expected), Money.Write(b.Arrived), Money.Write(b.Open),
                    b.Difference is { } d ? new MoneyDifferenceResponse(d.Kind, Money.Write(d.Amount), d.Since) : null) : null)).ToList()));

        money.MapGet("/bills", async (IActorAccessor actors, IOutsideMoneyService service, CancellationToken cancel) =>
            TypedResults.Ok((await service.BillsAsync(actors.Current!, cancel)).Select(b => new OutsideBillResponse(b.Id, b.Insurer, b.PatientNumber, Money.Write(b.Amount), b.SentOn, b.NotedBy, b.NotedAt, b.TakenBack)).ToList()));
        money.MapPost("/bills", async (OutsideBillRequest request, [FromHeader(Name = "Idempotency-Key")] Guid key, IActorAccessor actors, IOutsideMoneyService service, CancellationToken cancel) =>
            Made(await service.NoteBillAsync(actors.Current!, request.RecordId, key, Money.Read(request.Amount), request.SentOn, cancel)));
        money.MapPost("/bills/{id:guid}/take-back", async (Guid id, TakeBackRequest request, IActorAccessor actors, IOutsideMoneyService service, CancellationToken cancel) =>
            Done(await service.TakeBillBackAsync(actors.Current!, id, request.Reason, cancel)));

        money.MapGet("/received", async (IActorAccessor actors, IOutsideMoneyService service, CancellationToken cancel) =>
            TypedResults.Ok((await service.PaymentsAsync(actors.Current!, cancel)).Select(p => new OutsidePaymentResponse(p.Id, p.Insurer, Money.Write(p.Amount), p.ArrivedOn, p.Way, p.Reference, p.NotedBy, p.NotedAt,
                Money.Write(p.NotMatched), p.TakenBack, [.. p.Parts.Select(x => new OutsidePartResponse(x.BillId, x.PatientNumber, Money.Write(x.Amount)))])).ToList()));
        money.MapPost("/received", async (OutsideMoneyRequest request, [FromHeader(Name = "Idempotency-Key")] Guid key, IActorAccessor actors, IOutsideMoneyService service, CancellationToken cancel) =>
            Made(await service.NotePaymentAsync(actors.Current!, request.InsurerId, key, new ReceivedFacts(Money.Read(request.Amount), request.ArrivedOn, request.Way!.Value, request.Reference),
                [.. request.Bills.Select(b => (b.BillId, Money.Read(b.Amount)))], request.IsAnother, cancel)));
        money.MapPost("/received/{id:guid}/take-back", async (Guid id, TakeBackRequest request, IActorAccessor actors, IOutsideMoneyService service, CancellationToken cancel) =>
            Done(await service.TakePaymentBackAsync(actors.Current!, id, request.Reason, cancel)));
    }

    private static Results<Created<CreatedResponse>, NotFound> Made(Guid? id) => id is { } made ? TypedResults.Created((string?)null, new CreatedResponse(made)) : TypedResults.NotFound();

    private static Results<NoContent, NotFound> Done(bool done) => done ? TypedResults.NoContent() : TypedResults.NotFound();
}
