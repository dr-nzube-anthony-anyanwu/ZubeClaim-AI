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
}

/// <summary>Everything the decision depends on. A null part means the information is missing.</summary>
public sealed record CoverageFacts(
    DatePeriod? Contract, EnrollmentFacts? Enrollment, ServiceFacts? Service);
public sealed record EnrollmentFacts(DatePeriod Period, DateOnly FirstEnrolledOn, DatePeriod PlanPeriod);
public sealed record ServiceFacts(bool IsCovered, decimal Price, decimal MemberPercent, int WaitingDays);

public sealed record CoverageDecision(CoverageOutcome Outcome, CoverageReason Reason, decimal? MemberShare = null);

/// <summary>
/// The coverage rules. No database, clock or randomness: the same facts always give the same answer,
/// and the rule version is stored with each answer so it can be explained later.
/// </summary>
public static class CoverageEvaluator
{
    public const string RuleVersion = "2026.1";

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

        return serviceDate < enrollment.FirstEnrolledOn.AddDays(service.WaitingDays)
            ? No(CoverageReason.WaitingPeriod)
            : new CoverageDecision(CoverageOutcome.Covered, CoverageReason.None,
                Naira.Split(service.Price, service.MemberPercent).Member);
    }

    private static CoverageDecision No(CoverageReason reason) => new(CoverageOutcome.NotCovered, reason);
}
