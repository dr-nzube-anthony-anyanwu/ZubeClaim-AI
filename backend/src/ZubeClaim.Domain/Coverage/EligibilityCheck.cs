namespace ZubeClaim.Domain.Coverage;

/// <summary>
/// A record of one question and its answer. It keeps no member number or birth date; when nobody matched,
/// it keeps only that fact.
/// </summary>
public sealed class EligibilityCheck
{
    public static readonly TimeSpan Validity = TimeSpan.FromHours(24);

    private EligibilityCheck() { }

    public Guid Id { get; private set; }
    public Guid ProviderId { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid CheckedBy { get; private set; }
    public Guid? EnrollmentId { get; private set; }
    public DateOnly ServiceDate { get; private set; }

    /// <summary>Null when the clinic asked for all benefits of one person.</summary>
    public string? ServiceCode { get; private set; }
    public CoverageOutcome Outcome { get; private set; }
    public CoverageReason Reason { get; private set; }
    public decimal? MemberShare { get; private set; }
    public string RuleVersion { get; private set; } = null!;
    public DateTimeOffset CheckedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }

    public static EligibilityCheck Record(Guid providerId, Guid insurerId, Guid checkedBy, Guid? enrollmentId,
        DateOnly serviceDate, string? serviceCode, CoverageDecision decision, DateTimeOffset now) => new()
        {
            Id = Guid.CreateVersion7(now),
            ProviderId = providerId,
            InsurerId = insurerId,
            CheckedBy = checkedBy,
            EnrollmentId = enrollmentId,
            ServiceDate = serviceDate,
            ServiceCode = serviceCode,
            Outcome = decision.Outcome,
            Reason = decision.Reason,
            MemberShare = decision.MemberShare,
            RuleVersion = CoverageEvaluator.RuleVersion,
            CheckedAt = now,
            ExpiresAt = now + Validity,
        };
}
