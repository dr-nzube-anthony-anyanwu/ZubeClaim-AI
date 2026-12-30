using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Domain.Visits;

public enum VisitState
{
    Open,

    /// <summary>Its claim went to the insurer. The visit can no longer change.</summary>
    Sent,

    /// <summary>The clinic ended it without a claim.</summary>
    Closed,
}

/// <summary>
/// One patient, one clinic, one day of care. It connects the coverage check, the requests before treatment and the claim, so
/// nothing is typed twice. It decides nothing, and only the clinic sees it (ADR-037).
/// </summary>
public sealed class Visit
{
    /// <summary>The same time as for a late request before treatment.</summary>
    public const int DaysAfterCare = 14;

    private Visit() { }

    public Guid Id { get; private set; }
    public Guid ProviderId { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid MemberId { get; private set; }
    public Guid EnrollmentId { get; private set; }

    /// <summary>The newest one. A check is good for 24 hours; a visit may last longer.</summary>
    public Guid EligibilityCheckId { get; private set; }
    public DateOnly ServiceDate { get; private set; }
    public VisitState State { get; private set; }

    /// <summary>Who sent the patient, if the plan wants to know. No medical reason.</summary>
    public string? ReferredBy { get; private set; }
    public DateOnly? ReferredOn { get; private set; }
    public int Version { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public DateOnly LastDay => ServiceDate.AddDays(DaysAfterCare);

    public static Visit Open(Guid providerId, Guid insurerId, Guid memberId, Guid enrollmentId, Guid checkId, DateOnly serviceDate, Guid createdBy, DateTimeOffset now)
    {
        if (BusinessCalendar.Today(now) > serviceDate.AddDays(DaysAfterCare))
        {
            throw new DomainRuleException($"A visit can be opened up to {DaysAfterCare} days after the day of care. You can still start a claim without a visit.");
        }

        return new Visit
        {
            Id = Guid.CreateVersion7(now),
            ProviderId = providerId,
            InsurerId = insurerId,
            MemberId = memberId,
            EnrollmentId = enrollmentId,
            EligibilityCheckId = checkId,
            ServiceDate = serviceDate,
            State = VisitState.Open,
            Version = 1,
            CreatedBy = createdBy,
            CreatedAt = now,
        };
    }

    public bool IsUsable(DateTimeOffset now) => State is VisitState.Open && BusinessCalendar.Today(now) <= LastDay;

    public void RequireUsable(DateTimeOffset now)
    {
        if (State is not VisitState.Open)
        {
            throw new ClaimConflictException(State is VisitState.Sent ? "The claim of this visit was sent, so the visit cannot change." : "This visit is closed.");
        }

        if (!IsUsable(now))
        {
            throw new ClaimConflictException($"A visit can be used up to {DaysAfterCare} days after the day of care.");
        }
    }

    public void RequireVersion(int seen)
    {
        if (seen != Version)
        {
            throw new ClaimConflictException("Someone changed this visit. Reload it and try again.");
        }
    }

    public void Describe(string? referredBy, DateOnly? referredOn)
    {
        if (string.IsNullOrWhiteSpace(referredBy) != referredOn is null)
        {
            throw new DomainRuleException("Say both who referred the patient and when, or neither.");
        }

        if (referredOn > ServiceDate)
        {
            throw new DomainRuleException("A referral cannot be later than the day of care.");
        }

        ReferredBy = referredOn is null ? null : PlainText.Require(referredBy!, "referring doctor or clinic", 100);
        ReferredOn = referredOn;
        Version++;
    }

    /// <summary>A newer check of the same person under the same enrollment.</summary>
    public void CheckedAgain(Guid checkId)
    {
        EligibilityCheckId = checkId;
        Version++;
    }

    public void Close()
    {
        State = VisitState.Closed;
        Version++;
    }

    /// <summary>What the claim says about the referral, for the insurer.</summary>
    public string? ReferralNote => ReferredBy is null ? null : $"Referred by {ReferredBy} on {ReferredOn:yyyy-MM-dd}.";
}

/// <summary>A service of the plan with the clinic's own price. Typed once, then used for requests and the claim.</summary>
public sealed class VisitLine : IPricedLine
{
    public const int Most = ClaimLine.Most;

    private VisitLine() { }

    public Guid Id { get; private set; }
    public Guid VisitId { get; private set; }
    public int Position { get; private set; }
    public string ServiceCode { get; private set; } = null!;

    /// <summary>The plan's own words.</summary>
    public string Description { get; private set; } = null!;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal Amount { get; private set; }
    public EyeSide Eye { get; private set; }

    public static VisitLine Create(Guid visitId, int position, string serviceCode, string description, int quantity, decimal unitPrice, EyeSide eye, DateTimeOffset now)
    {
        // The claim's own rules, so that what fits here also fits there.
        var line = ClaimLine.Create(visitId, position, serviceCode, description, quantity, unitPrice, now, eye);
        return new VisitLine
        {
            Id = line.Id,
            VisitId = visitId,
            Position = position,
            ServiceCode = line.ServiceCode,
            Description = line.Description,
            Quantity = line.Quantity,
            UnitPrice = line.UnitPrice,
            Amount = line.Amount,
            Eye = eye,
        };
    }
}
