using ZubeClaim.Domain.Claims;

namespace ZubeClaim.Domain.Settlements;

public enum SettlementKind
{
    Payment,

    /// <summary>Takes a payment back with an opposite entry. The original stays as it was.</summary>
    Reversal,
}

public enum SettlementState
{
    Prepared,

    /// <summary>
    /// Handed to the payment service, answer not known yet. It is never sent as a new payment from here;
    /// we first ask the service what happened.
    /// </summary>
    Sending,
    Paid,
    Failed,
    Cancelled,
}

/// <summary>
/// One simulated payment for one decision. Its ID is also the key given to the payment service, so sending the same
/// settlement again can never pay twice. No real money is involved anywhere.
/// </summary>
public sealed class Settlement
{
    /// <summary>How long a clinic can appeal a partly approved claim before it becomes payable by itself.</summary>
    public static readonly TimeSpan AppealWindow = TimeSpan.FromDays(14);

    private Settlement() { }

    public Guid Id { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid ProviderId { get; private set; }
    public Guid ClaimId { get; private set; }
    public Guid DecisionId { get; private set; }
    public SettlementKind Kind { get; private set; }
    public Guid? ReversesId { get; private set; }
    public decimal Amount { get; private set; }
    public SettlementState State { get; private set; }
    public string? Reason { get; private set; }
    public Guid PreparedBy { get; private set; }
    public DateTimeOffset PreparedAt { get; private set; }
    public Guid? AuthorizedBy { get; private set; }
    public DateTimeOffset? AuthorizedAt { get; private set; }
    public int Attempts { get; private set; }
    public string? Reference { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public static Settlement Prepare(Claim claim, ClaimDecision decision, Guid by, DateTimeOffset now) =>
        decision.InsurerPays <= 0
            ? throw new DomainRuleException("The insurer has nothing to pay for this claim.")
            : new Settlement
            {
                Id = Guid.CreateVersion7(now),
                InsurerId = claim.InsurerId,
                ProviderId = claim.ProviderId,
                ClaimId = claim.Id,
                DecisionId = decision.Id,
                Kind = SettlementKind.Payment,
                Amount = decision.InsurerPays,
                State = SettlementState.Prepared,
                PreparedBy = by,
                PreparedAt = now,
            };

    public Settlement PrepareReversal(string reason, Guid by, DateTimeOffset now) =>
        Kind is not SettlementKind.Payment || State is not SettlementState.Paid
            ? throw new ClaimConflictException("Only a completed payment can be reversed.")
            : new Settlement
            {
                Id = Guid.CreateVersion7(now),
                InsurerId = InsurerId,
                ProviderId = ProviderId,
                ClaimId = ClaimId,
                DecisionId = DecisionId,
                Kind = SettlementKind.Reversal,
                ReversesId = Id,
                Amount = Amount,
                State = SettlementState.Prepared,
                Reason = PlainNote.Require(reason),
                PreparedBy = by,
                PreparedAt = now,
            };

    public void Authorize(Guid by, DateTimeOffset now)
    {
        if (State is not (SettlementState.Prepared or SettlementState.Failed))
        {
            throw new ClaimConflictException("This payment was already authorized or closed.");
        }

        if (by == PreparedBy)
        {
            throw new DomainRuleException("The person who prepared a payment cannot authorize it.");
        }

        State = SettlementState.Sending;
        AuthorizedBy = by;
        AuthorizedAt = now;
        Attempts++;
    }

    public void Complete(string reference, DateTimeOffset now)
    {
        RequireSending();
        State = SettlementState.Paid;
        Reference = reference;
        CompletedAt = now;
    }

    public void Fail()
    {
        RequireSending();
        State = SettlementState.Failed;
    }

    public void Cancel()
    {
        if (State is not (SettlementState.Prepared or SettlementState.Failed))
        {
            throw new ClaimConflictException("A payment that was sent cannot be cancelled. Reverse it instead.");
        }

        State = SettlementState.Cancelled;
    }

    private void RequireSending()
    {
        if (State is not SettlementState.Sending)
        {
            throw new ClaimConflictException("This payment is not waiting for an answer.");
        }
    }
}

public enum LedgerAccount
{
    /// <summary>What claims have cost the insurer.</summary>
    ClaimsCost,

    /// <summary>The pretend bank account.</summary>
    SimulatedBank,
}

/// <summary>
/// Double-entry bookkeeping: every movement is written twice, once where money leaves and once where it arrives,
/// so the entries of one settlement always add up to zero. Entries are only ever added.
/// </summary>
public sealed class LedgerEntry
{
    private LedgerEntry() { }

    public Guid Id { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid SettlementId { get; private set; }
    public LedgerAccount Account { get; private set; }

    /// <summary>Positive adds to the account, negative takes from it.</summary>
    public decimal Amount { get; private set; }
    public DateTimeOffset At { get; private set; }

    public static IReadOnlyList<LedgerEntry> For(Settlement settlement, DateTimeOffset now)
    {
        var cost = settlement.Kind is SettlementKind.Payment ? settlement.Amount : -settlement.Amount;
        return [Create(settlement, LedgerAccount.ClaimsCost, cost, now), Create(settlement, LedgerAccount.SimulatedBank, -cost, now)];
    }

    private static LedgerEntry Create(Settlement settlement, LedgerAccount account, decimal amount, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        InsurerId = settlement.InsurerId,
        SettlementId = settlement.Id,
        Account = account,
        Amount = amount,
        At = now,
    };
}
