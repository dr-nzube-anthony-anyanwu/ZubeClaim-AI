using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Security;
using ZubeClaim.Application.Settlements;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Settlements;

namespace ZubeClaim.Api.Endpoints;

public sealed record PrepareRequest(Guid ClaimId);
public sealed record ReasonRequest([property: Required, StringLength(1000)] string Reason);
public sealed record SecondApprovalRequest([property: Required, RegularExpression(Money.Pattern)] string Amount);
public sealed record PayableResponse(Guid ClaimId, string Clinic, string MemberNumber, ClaimState State, string Amount);
public sealed record SettlementResponse(Guid Id, Guid ClaimId, string Clinic, string MemberNumber, SettlementKind Kind, Guid? ReversesId, string Amount,
    SettlementState State, string? Reason, string? Reference, bool PreparedByMe, DateTimeOffset PreparedAt, DateTimeOffset? CompletedAt);
public sealed record SettlementStateResponse(SettlementState State);
public sealed record LedgerLineResponse(Guid SettlementId, LedgerAccount Account, string Amount, DateTimeOffset At);
public sealed record LedgerResponse(string ClaimsCost, string SimulatedBank, string Total, IReadOnlyList<LedgerLineResponse> Entries);
public sealed record DifferenceResponse(Guid SettlementId, DifferenceKind Kind, string? Ours, string? Theirs);
public sealed record ReconciliationResponse(int Matched, IReadOnlyList<DifferenceResponse> Differences);
public sealed record SecondApprovalResponse(string Amount);

/// <summary>Pretend money only (ADR-006). There is no way to connect a real payment company here.</summary>
public sealed class SettlementEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var read = endpoints.MapGroup("/api/v1").RequireAuthorization(Policies.FinanceReaders);
        read.MapGet("/settlements", async (IActorAccessor actors, ISettlementService service, CancellationToken cancel) =>
            TypedResults.Ok((await service.ListAsync(actors.Current!, cancel)).Select(s => new SettlementResponse(s.Id, s.ClaimId, s.Clinic, s.MemberNumber,
                s.Kind, s.ReversesId, Money.Write(s.Amount), s.State, s.Reason, s.Reference, s.PreparedByMe, s.PreparedAt, s.CompletedAt))));
        read.MapGet("/ledger", async (IActorAccessor actors, ISettlementService service, CancellationToken cancel) =>
        {
            var ledger = await service.GetLedgerAsync(actors.Current!, cancel);
            return TypedResults.Ok(new LedgerResponse(Money.Write(ledger.ClaimsCost), Money.Write(ledger.SimulatedBank), Money.Write(ledger.Total),
                [.. ledger.Entries.Select(e => new LedgerLineResponse(e.SettlementId, e.Account, Money.Write(e.Amount), e.At))]));
        });

        var pay = endpoints.MapGroup("/api/v1").RequireAuthorization(Policies.SettlementOfficer);
        pay.MapGet("/settlements/payable", async (IActorAccessor actors, ISettlementService service, CancellationToken cancel) =>
            TypedResults.Ok((await service.ListPayableAsync(actors.Current!, cancel))
                .Select(p => new PayableResponse(p.ClaimId, p.Clinic, p.MemberNumber, p.State, Money.Write(p.Amount)))));
        pay.MapPost("/settlements", async (PrepareRequest request, IActorAccessor actors, ISettlementService service, CancellationToken cancel) =>
            Created(await service.PrepareAsync(actors.Current!, request.ClaimId, cancel)));
        pay.MapPost("/settlements/{id:guid}/reverse", async (Guid id, ReasonRequest request, IActorAccessor actors, ISettlementService service, CancellationToken cancel) =>
            Created(await service.PrepareReversalAsync(actors.Current!, id, request.Reason, cancel)));
        pay.MapPost("/settlements/{id:guid}/authorize", async (Guid id, IActorAccessor actors, ISettlementService service, CancellationToken cancel) =>
            State(await service.AuthorizeAsync(actors.Current!, id, cancel)));
        pay.MapPost("/settlements/{id:guid}/check", async (Guid id, IActorAccessor actors, ISettlementService service, CancellationToken cancel) =>
            State(await service.CheckAsync(actors.Current!, id, cancel)));
        pay.MapPost("/settlements/{id:guid}/cancel", async Task<Results<NoContent, NotFound>> (Guid id, IActorAccessor actors, ISettlementService service, CancellationToken cancel) =>
            await service.CancelAsync(actors.Current!, id, cancel) ? TypedResults.NoContent() : TypedResults.NotFound());
        pay.MapPost("/reconciliations", async (IActorAccessor actors, ISettlementService service, CancellationToken cancel) =>
        {
            var result = await service.ReconcileAsync(actors.Current!, cancel);
            return TypedResults.Ok(new ReconciliationResponse(result.Matched, [.. result.Differences.Select(d => new DifferenceResponse(
                d.SettlementId, d.Kind, d.Ours is { } ours ? Money.Write(ours) : null, d.Theirs is { } theirs ? Money.Write(theirs) : null))]));
        });

        endpoints.MapGet("/api/v1/insurer-settings/second-approval", async (IActorAccessor actors, ISettlementService service, CancellationToken cancel) =>
            TypedResults.Ok(new SecondApprovalResponse(Money.Write(await service.GetSecondApprovalAboveAsync(actors.Current!, cancel)))))
            .RequireAuthorization(Policies.InsurerStaff);
        endpoints.MapPost("/api/v1/insurer-settings/second-approval", async (SecondApprovalRequest request, IActorAccessor actors, ISettlementService service, CancellationToken cancel) =>
        {
            await service.SetSecondApprovalAboveAsync(actors.Current!, Money.Read(request.Amount), cancel);
            return TypedResults.NoContent();
        }).RequireAuthorization(Policies.InsurerAdministrator);
    }

    private static Results<Created<CreatedResponse>, NotFound> Created(Guid? id) =>
        id is { } value ? TypedResults.Created((string?)null, new CreatedResponse(value)) : TypedResults.NotFound();

    private static Results<Ok<SettlementStateResponse>, NotFound> State(SettlementState? state) =>
        state is { } value ? TypedResults.Ok(new SettlementStateResponse(value)) : TypedResults.NotFound();
}
