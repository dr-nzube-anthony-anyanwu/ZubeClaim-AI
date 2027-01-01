using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Outside;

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
    public const int MostClaims = 100;
    public const int OldestDays = 730;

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
        var today = BusinessCalendar.Today(now);
        if (Naira.Require(facts.Amount, "amount that arrived") == 0)
        {
            throw new DomainRuleException("Enter how much arrived.");
        }

        if (facts.ArrivedOn > today || facts.ArrivedOn < today.AddDays(-OldestDays))
        {
            throw new DomainRuleException("The day must be today or in the last two years.");
        }

        if (parts.Count > MostClaims || parts.Select(p => p.ClaimId).Distinct().Count() != parts.Count || parts.Any(p => Naira.Require(p.Amount, "amount of a claim") == 0))
        {
            throw new DomainRuleException($"Name each claim once, with an amount, and at most {MostClaims} claims.");
        }

        if (parts.Sum(p => p.Amount) > facts.Amount)
        {
            throw new DomainRuleException("The claims add up to more than what arrived.");
        }

        var payment = new ReceivedPayment
        {
            Id = Guid.CreateVersion7(now),
            ProviderId = providerId,
            InsurerId = insurerId,
            CreationKey = creationKey,
            Amount = facts.Amount,
            ArrivedOn = facts.ArrivedOn,
            Way = facts.Way,
            Reference = string.IsNullOrWhiteSpace(facts.Reference) ? null : OutsideText.Require(facts.Reference, "reference", 60),
            Claims = parts.Count,
            NotedBy = by,
            NotedAt = now,
        };
        return (payment, [.. parts.Select(p => ReceivedPart.Create(payment.Id, p.ClaimId, p.Amount, now))]);
    }

    /// <summary>Probably the same money, written down a second time. A person decides.</summary>
    public bool LooksLike(ReceivedPayment other) => TakenBackAt is null && InsurerId == other.InsurerId && Amount == other.Amount
        && (Reference is null || other.Reference is null ? ArrivedOn == other.ArrivedOn : string.Equals(Reference, other.Reference, StringComparison.OrdinalIgnoreCase));

    public void TakeBack(string reason, Guid by, DateTimeOffset now)
    {
        if (TakenBackAt is not null)
        {
            throw new ClaimConflictException("This note was already taken back.");
        }

        if (reason.Trim().Length < 5)
        {
            throw new DomainRuleException("Say in a few words why, with at least 5 letters.");
        }

        (TakenBackReason, TakenBackBy, TakenBackAt) = (OutsideText.Require(reason, "reason", 300), by, now);
    }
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
