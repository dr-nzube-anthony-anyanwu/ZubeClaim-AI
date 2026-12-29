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
    YearlyLimitUsedUp,

    /// <summary>Only on a claim: the service needs an authorization and none that fits is linked.</summary>
    AuthorizationMissing,
}

/// <summary>
/// Everything the decision depends on. A null part means the information is missing. YearlyLeft is known only when a clinic
/// asks before care; the decision on a claim keeps the yearly limit by itself.
/// </summary>
public sealed record CoverageFacts(
    DatePeriod? Contract, EnrollmentFacts? Enrollment, ServiceFacts? Service, decimal? YearlyLeft = null);
public sealed record EnrollmentFacts(DatePeriod Period, DateOnly FirstEnrolledOn, DatePeriod PlanPeriod);
public sealed record ServiceFacts(bool IsCovered, decimal Price, MemberShare Share, int WaitingDays, BenefitRoom? Benefit = null,
    AuthorizedService? Authorized = null, bool AuthorizationMissing = false);

/// <summary>What the insurer agreed to before treatment, for one service. A claim never gets more than this.</summary>
public sealed record AuthorizedService(Guid LineId, int Units, decimal UnitCap, decimal Amount);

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
    public const string RuleVersion = "2026.4";

    /// <summary>Whether the person has a plan at this clinic on this date at all. The services are looked at one by one.</summary>
    public static CoverageDecision EvaluatePlan(CoverageFacts facts, DateOnly serviceDate) =>
        PlanProblem(facts, serviceDate) is { } problem ? No(problem) : new CoverageDecision(CoverageOutcome.Covered, CoverageReason.None);

    public static CoverageDecision Evaluate(CoverageFacts facts, DateOnly serviceDate)
    {
        if (PlanProblem(facts, serviceDate) is { } problem)
        {
            return No(problem);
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

        if (serviceDate < facts.Enrollment!.FirstEnrolledOn.AddDays(service.WaitingDays))
        {
            return No(CoverageReason.WaitingPeriod);
        }

        if (service.AuthorizationMissing)
        {
            return No(CoverageReason.AuthorizationMissing);
        }

        var (member, insurer) = Naira.Split(service.Price, service.Share);
        if (service.Benefit is { IsUsedUp: true })
        {
            return No(CoverageReason.BenefitUsedUp);
        }

        if (insurer > 0 && facts.YearlyLeft <= 0)
        {
            return No(CoverageReason.YearlyLimitUsedUp);
        }

        return insurer > service.Benefit?.AmountLeft || insurer > facts.YearlyLeft
            ? new CoverageDecision(CoverageOutcome.Covered, CoverageReason.None)
            : new CoverageDecision(CoverageOutcome.Covered, CoverageReason.None, member);
    }

    private static CoverageReason? PlanProblem(CoverageFacts facts, DateOnly serviceDate) =>
        facts.Contract?.Includes(serviceDate) is not true ? CoverageReason.NoContractOnDate
        : facts.Enrollment?.Period.Includes(serviceDate) is not true ? CoverageReason.NotEnrolledOnDate
        : !facts.Enrollment.PlanPeriod.Includes(serviceDate) ? CoverageReason.PlanNotEffective
        : null;

    private static CoverageDecision No(CoverageReason reason) => new(CoverageOutcome.NotCovered, reason);
}
