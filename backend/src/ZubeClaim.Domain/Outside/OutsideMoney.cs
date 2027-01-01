using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Receipts;

namespace ZubeClaim.Domain.Outside;

/// <summary>Why an insurer outside ZubeClaim said no, or yes only to a part, in the clinic's words.</summary>
public enum OutsideRefusal
{
    NotCovered,
    PriceTooHigh,
    LimitReached,
    NotInsured,
    PapersMissing,
    NoReasonGiven,
    Other,
}

/// <summary>
/// The clinic's own note that it sent a bill to an insurer outside ZubeClaim (ADR-043). Without it, no money is expected. It is never
/// edited: a mistake is taken back with a reason, and written down again.
/// </summary>
public sealed class OutsideBill
{
    private OutsideBill() { }

    public Guid Id { get; private set; }
    public Guid ProviderId { get; private set; }
    public Guid RecordId { get; private set; }

    /// <summary>Chosen by the browser, so sending the same form twice makes one note.</summary>
    public Guid CreationKey { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly SentOn { get; private set; }
    public Guid NotedBy { get; private set; }
    public DateTimeOffset NotedAt { get; private set; }
    public Guid? TakenBackBy { get; private set; }
    public DateTimeOffset? TakenBackAt { get; private set; }
    public string? TakenBackReason { get; private set; }

    public static OutsideBill Note(Guid providerId, Guid recordId, DateOnly serviceDate, Guid creationKey, decimal amount, DateOnly sentOn, Guid by, DateTimeOffset now)
    {
        if (sentOn < serviceDate || sentOn > BusinessCalendar.Today(now))
        {
            throw new DomainRuleException("The day of the bill must be between the day of care and today.");
        }

        return new OutsideBill
        {
            Id = Guid.CreateVersion7(now),
            ProviderId = providerId,
            RecordId = recordId,
            CreationKey = creationKey,
            Amount = Naira.Require(amount, "amount of the bill") == 0 ? throw new DomainRuleException("Enter the amount of the bill.") : amount,
            SentOn = sentOn,
            NotedBy = by,
            NotedAt = now,
        };
    }

    /// <summary>The smaller amount: an insurer that agreed to 36,000 does not owe 50,000, and nobody pays more than the bill.</summary>
    public static decimal Expected(decimal billed, decimal named) => Math.Min(billed, named);

    public void TakeBack(string reason, bool hasMoney, Guid by, DateTimeOffset now)
    {
        var why = MoneyNote.ReasonToTakeBack(reason, TakenBackAt is not null);
        if (hasMoney)
        {
            throw new ClaimConflictException("Money is noted for this bill. First take that note back.");
        }

        (TakenBackReason, TakenBackBy, TakenBackAt) = (why, by, now);
    }
}

/// <summary>The clinic's own note that money from an insurer outside ZubeClaim arrived. Kept apart from everything about claims here.</summary>
public sealed class OutsidePayment
{
    private OutsidePayment() { }

    public Guid Id { get; private set; }
    public Guid ProviderId { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid CreationKey { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly ArrivedOn { get; private set; }
    public ReceivedWay Way { get; private set; }
    public string? Reference { get; private set; }

    /// <summary>For how many bills it was. Fixed with the note, so nothing can be added later.</summary>
    public int Bills { get; private set; }
    public Guid NotedBy { get; private set; }
    public DateTimeOffset NotedAt { get; private set; }
    public Guid? TakenBackBy { get; private set; }
    public DateTimeOffset? TakenBackAt { get; private set; }
    public string? TakenBackReason { get; private set; }

    public static (OutsidePayment Payment, IReadOnlyList<OutsidePaymentPart> Parts) Note(Guid providerId, Guid insurerId, Guid creationKey, ReceivedFacts facts,
        IReadOnlyList<(Guid BillId, decimal Amount)> parts, Guid by, DateTimeOffset now)
    {
        MoneyNote.Check(facts, parts, "bill", now);
        var payment = new OutsidePayment
        {
            Id = Guid.CreateVersion7(now),
            ProviderId = providerId,
            InsurerId = insurerId,
            CreationKey = creationKey,
            Amount = facts.Amount,
            ArrivedOn = facts.ArrivedOn,
            Way = facts.Way,
            Reference = MoneyNote.Reference(facts.Reference),
            Bills = parts.Count,
            NotedBy = by,
            NotedAt = now,
        };
        return (payment, [.. parts.Select(p => OutsidePaymentPart.Create(payment.Id, p.BillId, p.Amount, now))]);
    }

    public bool LooksLike(OutsidePayment other) => TakenBackAt is null && InsurerId == other.InsurerId
        && MoneyNote.IsSimilar(new ReceivedFacts(Amount, ArrivedOn, Way, Reference), new ReceivedFacts(other.Amount, other.ArrivedOn, other.Way, other.Reference));

    public void TakeBack(string reason, Guid by, DateTimeOffset now) =>
        (TakenBackReason, TakenBackBy, TakenBackAt) = (MoneyNote.ReasonToTakeBack(reason, TakenBackAt is not null), by, now);
}

/// <summary>The part of the money that was for one bill.</summary>
public sealed class OutsidePaymentPart
{
    private OutsidePaymentPart() { }

    public Guid Id { get; private set; }
    public Guid PaymentId { get; private set; }
    public Guid BillId { get; private set; }
    public decimal Amount { get; private set; }

    internal static OutsidePaymentPart Create(Guid paymentId, Guid billId, decimal amount, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        PaymentId = paymentId,
        BillId = billId,
        Amount = amount,
    };
}
