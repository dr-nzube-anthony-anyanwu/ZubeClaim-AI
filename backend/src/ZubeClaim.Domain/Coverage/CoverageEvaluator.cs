namespace ZubeClaim.Domain.Coverage;

public enum CoverageOutcome
{
    Covered,
    NotCovered,

    /// <summary>We cannot tell. A person must look; it is never treated as yes or no.</summary>
    Unknown,
}

public enum CoverageReason
{
    None,
    NotConfirmed,
    NoContractOnDate,
    NotEnrolledOnDate,
    PlanNotEffective,
    ServiceNotListed,
    ServiceNotCovered,
    WaitingPeriod,

    /// <summary>The money or the number of pieces is used up. When and where is not said.</summary>
    BenefitUsedUp,
}

/// <summary>Everything the decision depends on. A null part means the information is missing.</summary>
public sealed record CoverageFacts(
    DatePeriod? Contract, EnrollmentFacts? Enrollment, ServiceFacts? Service);
public sealed record EnrollmentFacts(DatePeriod Period, DateOnly FirstEnrolledOn, DatePeriod PlanPeriod);
public sealed record ServiceFacts(bool IsCovered, decimal Price, MemberShare Share, int WaitingDays, BenefitRoom? Benefit = null);

/// <summary>What is left of a benefit on the date of service, before this claim. Null means "no such limit".</summary>
public sealed record BenefitRoom(Guid Id, string Name, int? UnitsLeft, decimal? AmountLeft)
{
    public bool IsUsedUp => UnitsLeft <= 0 || AmountLeft <= 0;
}

public sealed record CoverageDecision(CoverageOutcome Outcome, CoverageReason Reason, decimal? MemberShare = null)
{
    /// <summary>Covered, but less than the full price is left. The member may pay more, so no share is promised.</summary>
    public bool IsPartlyUsed => Outcome is CoverageOutcome.Covered && MemberShare is null;
}

/// <summary>
/// The coverage rules. No database, clock or randomness: the same facts always give the same answer,
/// and the rule version is stored with each answer so it can be explained later.
/// </summary>
public static class CoverageEvaluator
{
    public const string RuleVersion = "2026.2";

    public static CoverageDecision Evaluate(CoverageFacts facts, DateOnly serviceDate)
    {
        if (facts.Contract?.Includes(serviceDate) is not true)
        {
            return No(CoverageReason.NoContractOnDate);
        }

        if (facts.Enrollment is not { } enrollment || !enrollment.Period.Includes(serviceDate))
        {
            return No(CoverageReason.NotEnrolledOnDate);
        }

        if (!enrollment.PlanPeriod.Includes(serviceDate))
        {
            return No(CoverageReason.PlanNotEffective);
        }

        // The plan says nothing about this service, so we do not guess.
        if (facts.Service is not { } service)
        {
            return new CoverageDecision(CoverageOutcome.Unknown, CoverageReason.ServiceNotListed);
        }

        if (!service.IsCovered)
        {
            return No(CoverageReason.ServiceNotCovered);
        }

        if (serviceDate < enrollment.FirstEnrolledOn.AddDays(service.WaitingDays))
        {
            return No(CoverageReason.WaitingPeriod);
        }

        var (member, insurer) = Naira.Split(service.Price, service.Share);
        return service.Benefit switch
        {
            { IsUsedUp: true } => No(CoverageReason.BenefitUsedUp),
            { AmountLeft: { } left } when insurer > left => new CoverageDecision(CoverageOutcome.Covered, CoverageReason.None),
            _ => new CoverageDecision(CoverageOutcome.Covered, CoverageReason.None, member),
        };
    }

    private static CoverageDecision No(CoverageReason reason) => new(CoverageOutcome.NotCovered, reason);
}
