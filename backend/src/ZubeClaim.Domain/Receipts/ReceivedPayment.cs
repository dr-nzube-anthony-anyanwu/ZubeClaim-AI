namespace ZubeClaim.Domain.Receipts;

public enum ReceivedWay
{
    BankTransfer,
    Cheque,
    Other,
}

/// <summary>What the clinic writes down about money that arrived.</summary>
public sealed record ReceivedFacts(decimal Amount, DateOnly ArrivedOn, ReceivedWay Way, string? Reference);

/// <summary>
/// The clinic's own note that money arrived (ADR-043). It is not a payment: it changes no claim, no decision and no ledger entry.
/// It is never edited. A mistake is taken back with a reason, and written down again.
/// </summary>
public sealed class ReceivedPayment
{
    public const int MostClaims = MoneyNote.MostParts;

    private ReceivedPayment() { }

    public Guid Id { get; private set; }
    public Guid ProviderId { get; private set; }
    public Guid InsurerId { get; private set; }

    /// <summary>Chosen by the browser, so sending the same form twice makes one note.</summary>
    public Guid CreationKey { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly ArrivedOn { get; private set; }
    public ReceivedWay Way { get; private set; }

    /// <summary>The text on the bank statement or the cheque.</summary>
    public string? Reference { get; private set; }

    /// <summary>For how many claims it was. Fixed with the note, so nothing can be added later.</summary>
    public int Claims { get; private set; }
    public Guid NotedBy { get; private set; }
    public DateTimeOffset NotedAt { get; private set; }
    public Guid? TakenBackBy { get; private set; }
    public DateTimeOffset? TakenBackAt { get; private set; }
    public string? TakenBackReason { get; private set; }

    public static (ReceivedPayment Payment, IReadOnlyList<ReceivedPart> Parts) Note(Guid providerId, Guid insurerId, Guid creationKey, ReceivedFacts facts,
        IReadOnlyList<(Guid ClaimId, decimal Amount)> parts, Guid by, DateTimeOffset now)
    {
        MoneyNote.Check(facts, parts, "claim", now);
        var payment = new ReceivedPayment
        {
            Id = Guid.CreateVersion7(now),
            ProviderId = providerId,
            InsurerId = insurerId,
            CreationKey = creationKey,
            Amount = facts.Amount,
            ArrivedOn = facts.ArrivedOn,
            Way = facts.Way,
            Reference = MoneyNote.Reference(facts.Reference),
            Claims = parts.Count,
            NotedBy = by,
            NotedAt = now,
        };
        return (payment, [.. parts.Select(p => ReceivedPart.Create(payment.Id, p.ClaimId, p.Amount, now))]);
    }

    /// <summary>Probably the same money, written down a second time. A person decides.</summary>
    public bool LooksLike(ReceivedPayment other) => TakenBackAt is null && InsurerId == other.InsurerId
        && MoneyNote.IsSimilar(new ReceivedFacts(Amount, ArrivedOn, Way, Reference), new ReceivedFacts(other.Amount, other.ArrivedOn, other.Way, other.Reference));

    public void TakeBack(string reason, Guid by, DateTimeOffset now) =>
        (TakenBackReason, TakenBackBy, TakenBackAt) = (MoneyNote.ReasonToTakeBack(reason, TakenBackAt is not null), by, now);
}

/// <summary>The part of the money that was for one claim. What is left over is not matched to any claim.</summary>
public sealed class ReceivedPart
{
    private ReceivedPart() { }

    public Guid Id { get; private set; }
    public Guid PaymentId { get; private set; }
    public Guid ClaimId { get; private set; }
    public decimal Amount { get; private set; }

    internal static ReceivedPart Create(Guid paymentId, Guid claimId, decimal amount, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        PaymentId = paymentId,
        ClaimId = claimId,
        Amount = amount,
    };
}
