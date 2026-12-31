using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ZubeClaim.Application.Security;
using ZubeClaim.Application.Settlements;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Settlements;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Settlements;

/// <summary>
/// Pays an approved claim exactly once. The order matters: first we save "sending", then we call the payment service,
/// then we save the answer. If anything stops in between, the payment stays "sending" and we ask what happened
/// instead of paying again.
/// </summary>
public sealed partial class SettlementService(ActorTransaction transactions, AuditTrail audit, IPaymentService payments,
    TimeProvider clock, ILogger<SettlementService> logger) : ISettlementService
{
    /// <summary>A payment sent a moment ago may still be on its way, so "not found" is not believed yet.</summary>
    public static readonly TimeSpan OnItsWay = TimeSpan.FromMinutes(1);

    private sealed record Label(Guid ClaimId, string Partner, string MemberNumber);
    private sealed record Effective(Guid Id, decimal InsurerPays);

    public Task<IReadOnlyList<PayableView>> ListPayableAsync(Actor actor, CancellationToken cancellationToken) =>
        AsOfficerAsync<IReadOnlyList<PayableView>>(actor, async (database, _) =>
        {
            var claims = await database.Claims.AsNoTracking()
                .Where(c => c.State == ClaimState.Approved || c.State == ClaimState.PartiallyApproved)
                .OrderBy(c => c.CreatedAt).Take(500).ToListAsync(cancellationToken);
            var labels = await LabelsAsync(database, cancellationToken);
            List<PayableView> result = [];
            foreach (var claim in claims)
            {
                if (await IsPayableAsync(database, claim.Id, cancellationToken) &&
                    await EffectiveAsync(database, claim.Id, cancellationToken) is { } decision)
                {
                    result.Add(new PayableView(claim.Id, labels[claim.Id].Partner, labels[claim.Id].MemberNumber, claim.State, decision.InsurerPays));
                }
            }

            return result;
        }, cancellationToken);

    public Task<IReadOnlyList<SettlementView>> ListAsync(Actor actor, CancellationToken cancellationToken) =>
        AsReaderAsync<IReadOnlyList<SettlementView>>(actor, async (database, insurer) =>
        {
            var labels = await LabelsAsync(database, cancellationToken);
            return [.. (await database.Settlements.AsNoTracking().Where(s => s.InsurerId == insurer)
                .OrderByDescending(s => s.PreparedAt).Take(500).ToListAsync(cancellationToken))
                .Select(s => new SettlementView(s.Id, s.ClaimId, labels[s.ClaimId].Partner, labels[s.ClaimId].MemberNumber, s.Kind, s.ReversesId, s.Amount,
                    s.State, s.Reason, s.Reference, s.PreparedBy == actor.UserId, s.PreparedAt, s.CompletedAt))];
        }, cancellationToken);

    public Task<Guid?> PrepareAsync(Actor actor, Guid claimId, CancellationToken cancellationToken) =>
        AsOfficerAsync(actor, async (database, _) =>
        {
            if (await LockClaimAsync(database, claimId, cancellationToken) is not { } claim)
            {
                return (Guid?)null;
            }

            await RequireMayPayAsync(database, claimId, cancellationToken);
            if (!await IsPayableAsync(database, claimId, cancellationToken) ||
                await EffectiveAsync(database, claimId, cancellationToken) is not { } effective)
            {
                throw new ClaimConflictException(claim.State is ClaimState.PartiallyApproved
                    ? "The clinic has not accepted this decision, and it can still appeal."
                    : "This claim is not ready to be paid, or its payment was already prepared.");
            }

            var decision = await database.ClaimDecisions.AsNoTracking().SingleAsync(d => d.Id == effective.Id, cancellationToken);
            var settlement = Settlement.Prepare(claim, decision, actor.UserId, clock.GetUtcNow());
            database.Settlements.Add(settlement);
            await database.SaveChangesAsync(cancellationToken);
            await StepAsync(database, actor, claim, ClaimState.SettlementPending, "settlement.prepared", cancellationToken);
            return settlement.Id;
        }, cancellationToken);

    public Task<Guid?> PrepareReversalAsync(Actor actor, Guid settlementId, string reason, CancellationToken cancellationToken) =>
        AsOfficerAsync(actor, async (database, _) =>
        {
            if (await LockAsync(database, settlementId, cancellationToken) is not var (payment, claim))
            {
                return (Guid?)null;
            }

            await RequireMayPayAsync(database, claim.Id, cancellationToken);
            var reversal = payment.PrepareReversal(reason, actor.UserId, clock.GetUtcNow());
            database.Settlements.Add(reversal);
            audit.Add("settlement.reversal_prepared", actor.UserId, claim.InsurerId, reversal.Id);
            await database.SaveChangesAsync(cancellationToken);
            return reversal.Id;
        }, cancellationToken);

    public async Task<SettlementState?> AuthorizeAsync(Actor actor, Guid settlementId, CancellationToken cancellationToken)
    {
        var order = await AsOfficerAsync(actor, async (database, _) =>
        {
            if (await LockAsync(database, settlementId, cancellationToken) is not var (settlement, claim))
            {
                return null;
            }

            await RequireMayPayAsync(database, claim.Id, cancellationToken);
            settlement.Authorize(actor.UserId, clock.GetUtcNow());
            audit.Add("settlement.authorized", actor.UserId, settlement.InsurerId, settlement.Id);
            await database.SaveChangesAsync(cancellationToken);
            if (settlement.Kind is SettlementKind.Payment && claim.State is ClaimState.SettlementFailed)
            {
                await StepAsync(database, actor, claim, ClaimState.SettlementPending, "settlement.retried", cancellationToken);
            }

            return new PaymentOrder(settlement.Id, settlement.InsurerId, settlement.ProviderId, settlement.Kind, settlement.Amount);
        }, cancellationToken);
        if (order is null)
        {
            return null;
        }

        // From here on the browser closing the page must not interrupt us.
        PaymentResult result;
        try
        {
            result = await payments.SendAsync(order, CancellationToken.None);
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            LogNoAnswer(logger, ex.GetType().Name);
            result = new PaymentResult(PaymentAnswer.NoAnswer);
        }

        return await RecordAsync(actor, settlementId, result, CancellationToken.None);
    }

    public async Task<SettlementState?> CheckAsync(Actor actor, Guid settlementId, CancellationToken cancellationToken)
    {
        var waiting = await AsOfficerAsync(actor, (database, insurer) => database.Settlements.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == settlementId && s.InsurerId == insurer, cancellationToken), cancellationToken);
        if (waiting is null || waiting.State is not SettlementState.Sending)
        {
            return waiting?.State;
        }

        var result = await payments.FindAsync(settlementId, cancellationToken);
        return result.Answer is PaymentAnswer.NotFound && clock.GetUtcNow() - waiting.AuthorizedAt < OnItsWay
            ? SettlementState.Sending
            : await RecordAsync(actor, settlementId, result, CancellationToken.None);
    }

    public Task<bool> CancelAsync(Actor actor, Guid settlementId, CancellationToken cancellationToken) =>
        AsOfficerAsync(actor, async (database, _) =>
        {
            if (await LockAsync(database, settlementId, cancellationToken) is not var (settlement, claim))
            {
                return false;
            }

            settlement.Cancel();
            audit.Add("settlement.cancelled", actor.UserId, settlement.InsurerId, settlement.Id);
            await database.SaveChangesAsync(cancellationToken);
            if (settlement.Kind is SettlementKind.Payment)
            {
                var outcome = await database.ClaimDecisions.Where(d => d.Id == settlement.DecisionId).Select(d => d.Outcome).SingleAsync(cancellationToken);
                await StepAsync(database, actor, claim, outcome, "settlement.returned", cancellationToken);
            }

            return true;
        }, cancellationToken);

    public Task<LedgerView> GetLedgerAsync(Actor actor, CancellationToken cancellationToken) =>
        AsReaderAsync(actor, async (database, _) =>
        {
            var totals = await database.LedgerEntries.GroupBy(e => e.Account)
                .Select(g => new { g.Key, Sum = g.Sum(e => e.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Sum, cancellationToken);
            var entries = await database.LedgerEntries.AsNoTracking().OrderByDescending(e => e.At).ThenBy(e => e.Account).Take(200)
                .Select(e => new LedgerLineView(e.SettlementId, e.Account, e.Amount, e.At)).ToListAsync(cancellationToken);
            var (cost, bank) = (totals.GetValueOrDefault(LedgerAccount.ClaimsCost), totals.GetValueOrDefault(LedgerAccount.SimulatedBank));
            return new LedgerView(cost, bank, cost + bank, entries);
        }, cancellationToken);

    public async Task<ReconciliationView> ReconcileAsync(Actor actor, CancellationToken cancellationToken)
    {
        RequireOfficer(actor);
        var theirs = await payments.ListAsync(actor.Organization!.Id, cancellationToken);
        return await AsOfficerAsync(actor, async (database, insurer) =>
        {
            var ours = await database.Settlements.AsNoTracking().Where(s => s.InsurerId == insurer)
                .Select(s => new OurPayment(s.Id, s.Kind, s.State, s.Amount, s.Reference)).ToListAsync(cancellationToken);
            var (matched, differences) = Reconciliation.Compare(ours, theirs);
            var run = ReconciliationRun.Create(insurer, actor.UserId, matched, differences.Count, clock.GetUtcNow());
            database.ReconciliationRuns.Add(run);
            audit.Add("settlement.reconciled", actor.UserId, insurer, run.Id, differences.Count == 0);
            await database.SaveChangesAsync(cancellationToken);
            return new ReconciliationView(matched, differences);
        }, cancellationToken);
    }

    public Task<decimal> GetSecondApprovalAboveAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync(actor, (database, insurer) => database.Database
            .SqlQuery<decimal>($"SELECT app.second_approval_above({insurer}) AS \"Value\"").SingleAsync(cancellationToken), cancellationToken);

    public async Task SetSecondApprovalAboveAsync(Actor actor, decimal amount, CancellationToken cancellationToken)
    {
        if (actor.Organization?.Role is not StaffRole.InsurerAdmin)
        {
            throw new DomainRuleException("Only the insurer's administrator can change this.");
        }

        await RunAsync(actor, async (database, insurer) =>
        {
            var before = await database.Database.SqlQuery<decimal>($"SELECT app.second_approval_above({insurer}) AS \"Value\"").SingleAsync(cancellationToken);
            if (await database.InsurerSettings.SingleOrDefaultAsync(s => s.InsurerId == insurer, cancellationToken) is { } settings)
            {
                settings.Change(amount);
            }
            else
            {
                database.InsurerSettings.Add(InsurerSettings.Create(insurer, amount));
            }

            audit.Add("settings.second_approval_changed", actor.UserId, insurer, insurer,
                detail: string.Create(System.Globalization.CultureInfo.InvariantCulture, $"NGN {before:0.00} to NGN {amount:0.00}"));
            return await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    /// <summary>Saves the service's answer once. The ledger entries belong to the same transaction.</summary>
    private Task<SettlementState?> RecordAsync(Actor actor, Guid settlementId, PaymentResult result, CancellationToken cancellationToken) =>
        AsOfficerAsync(actor, async (database, _) =>
        {
            if (await LockAsync(database, settlementId, cancellationToken) is not var (settlement, claim))
            {
                return (SettlementState?)null;
            }

            if (settlement.State is not SettlementState.Sending || result.Answer is PaymentAnswer.NoAnswer)
            {
                return settlement.State; // somebody recorded it first, or we still do not know
            }

            var now = clock.GetUtcNow();
            var isPayment = settlement.Kind is SettlementKind.Payment;
            if (result is not { Answer: PaymentAnswer.Paid, Reference: { } reference })
            {
                settlement.Fail();
                audit.Add("settlement.failed", actor.UserId, settlement.InsurerId, settlement.Id, succeeded: false);
                await database.SaveChangesAsync(cancellationToken);
                if (isPayment)
                {
                    await StepAsync(database, actor, claim, ClaimState.SettlementFailed, "claim.settlement_failed", cancellationToken);
                }

                return settlement.State;
            }

            settlement.Complete(reference, now);
            audit.Add("settlement.paid", actor.UserId, settlement.InsurerId, settlement.Id);
            await database.SaveChangesAsync(cancellationToken);
            database.LedgerEntries.AddRange(LedgerEntry.For(settlement, now));
            if (!isPayment)
            {
                foreach (var held in await database.BenefitReservations
                    .Where(r => r.ClaimId == claim.Id && r.ReleasedAt == null).ToListAsync(cancellationToken))
                {
                    held.Release(now); // the money came back, so the member's yearly limit does too
                }
            }

            await StepAsync(database, actor, claim, isPayment ? ClaimState.Settled : ClaimState.Reversed,
                isPayment ? "claim.settled" : "claim.reversed", cancellationToken);
            return settlement.State;
        }, cancellationToken);

    private async Task StepAsync(ZubeClaimDbContext database, Actor actor, Claim claim, ClaimState next, string action, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var from = claim.MoveTo(next, ClaimParty.Payer);
        database.ClaimEvents.Add(ClaimEvent.Record(claim, from, actor.UserId, null, now));
        audit.Add(action, actor.UserId, claim.InsurerId, claim.Id);
        if (next is ClaimState.Settled or ClaimState.Reversed)
        {
            database.Notices.Add(Notice.Create(claim.ProviderId, claim, now));
        }

        await database.SaveChangesAsync(cancellationToken);
    }

    private static async Task<(Settlement Settlement, Claim Claim)?> LockAsync(ZubeClaimDbContext database, Guid settlementId, CancellationToken cancellationToken)
    {
        var claimId = await database.Settlements.Where(s => s.Id == settlementId).Select(s => (Guid?)s.ClaimId).SingleOrDefaultAsync(cancellationToken);
        // Always the claim first and then the payment, so two people can never block each other forever.
        if (claimId is not { } id || await LockClaimAsync(database, id, cancellationToken) is not { } claim)
        {
            return null;
        }

        var settlement = await database.Settlements
            .FromSql($"SELECT * FROM app.settlements WHERE id = {settlementId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);
        return settlement is null ? null : (settlement, claim);
    }

    private static Task<Claim?> LockClaimAsync(ZubeClaimDbContext database, Guid claimId, CancellationToken cancellationToken) =>
        database.Claims.FromSql($"SELECT * FROM app.claims WHERE id = {claimId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);

    private static Task<bool> IsPayableAsync(ZubeClaimDbContext database, Guid claimId, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<bool>($"SELECT app.is_payable({claimId}) AS \"Value\"").SingleAsync(cancellationToken);

    private static Task<Effective?> EffectiveAsync(ZubeClaimDbContext database, Guid claimId, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<Effective>($"SELECT id AS \"Id\", insurer_pays AS \"InsurerPays\" FROM app.effective_decision({claimId})")
            .SingleOrDefaultAsync(cancellationToken);

    private static async Task RequireMayPayAsync(ZubeClaimDbContext database, Guid claimId, CancellationToken cancellationToken)
    {
        if (!await database.Database.SqlQuery<bool>($"SELECT app.may_pay({claimId}) AS \"Value\"").SingleAsync(cancellationToken))
        {
            throw new DomainRuleException("You reviewed this claim, or it is about you or your child. Another officer must handle its payment.");
        }
    }

    private static Task<Dictionary<Guid, Label>> LabelsAsync(ZubeClaimDbContext database, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<Label>($"SELECT claim_id AS \"ClaimId\", partner AS \"Partner\", member_number AS \"MemberNumber\" FROM app.claim_labels()")
            .ToDictionaryAsync(l => l.ClaimId, cancellationToken);

    private static void RequireOfficer(Actor actor)
    {
        if (actor.Organization?.Role is not StaffRole.SettlementOfficer)
        {
            throw new DomainRuleException("This is for the insurer's settlement officers.");
        }
    }

    private Task<T> AsOfficerAsync<T>(Actor actor, Func<ZubeClaimDbContext, Guid, Task<T>> work, CancellationToken cancellationToken)
    {
        RequireOfficer(actor);
        return RunAsync(actor, work, cancellationToken);
    }

    private Task<T> AsReaderAsync<T>(Actor actor, Func<ZubeClaimDbContext, Guid, Task<T>> work, CancellationToken cancellationToken) =>
        actor.Organization?.Role is StaffRole.SettlementOfficer or StaffRole.InsurerAdmin or StaffRole.Auditor
            ? RunAsync(actor, work, cancellationToken)
            : throw new DomainRuleException("This is for the insurer's finance staff.");

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Guid, Task<T>> work, CancellationToken cancellationToken) =>
        actor is { Organization: { } active, MustSetUpTwoSteps: false }
            ? transactions.RunAsync(actor.UserId, active.Id, database => work(database, active.Id), cancellationToken)
            : throw new DomainRuleException("First finish setting up your account.");

    [LoggerMessage(EventId = 2201, Level = LogLevel.Warning, Message = "The payment service gave no answer: {Reason}. The payment stays open until it is checked.")]
    private static partial void LogNoAnswer(ILogger logger, string reason);
}
