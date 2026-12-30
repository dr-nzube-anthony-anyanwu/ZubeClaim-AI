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

    /// <summary>Only on a claim: a coating or tint without a lens that is paid for.</summary>
    ExtraWithoutLens,
}

/// <summary>
/// Everything the decision depends on. A null part means the information is missing. YearlyLeft is known only when a clinic
/// asks before care; the decision on a claim keeps the yearly limit by itself.
/// </summary>
public sealed record CoverageFacts(
    DatePeriod? Contract, EnrollmentFacts? Enrollment, ServiceFacts? Service, decimal? YearlyLeft = null);
public sealed record EnrollmentFacts(DatePeriod Period, DateOnly FirstEnrolledOn, DatePeriod PlanPeriod);
public sealed record ServiceFacts(bool IsCovered, decimal Price, MemberShare Share, int WaitingDays, BenefitRoom? Benefit = null,
    AuthorizedService? Authorized = null, bool AuthorizationMissing = false, GlassesPart Part = GlassesPart.None)
{
    /// <summary>Pieces of this service that still fit. Null means "no such limit".</summary>
    public int? PiecesLeft => Benefit?.PiecesLeft(Part);
}

/// <summary>What the insurer agreed to before treatment, for one service. A claim never gets more than this.</summary>
public sealed record AuthorizedService(Guid LineId, int Units, decimal UnitCap, decimal Amount);

/// <summary>
/// What is left of a benefit on the date of service, before this claim. Null means "no such limit". A benefit that counts pairs
/// has frames and lenses instead of units.
/// </summary>
public sealed record BenefitRoom(Guid Id, string Name, int? UnitsLeft, decimal? AmountLeft, int? FramesLeft = null, int? LensesLeft = null, LargerRoom? Larger = null)
{
    public bool CountsPairs => FramesLeft is not null;

    /// <summary>The smaller rest decides.</summary>
    public decimal? MoneyLeft => AmountLeft is null ? Larger?.AmountLeft : Larger?.AmountLeft is { } above ? Math.Min(AmountLeft.Value, above) : AmountLeft;

    public int? PiecesLeft(GlassesPart part)
    {
        if (!CountsPairs)
        {
            return UnitsLeft;
        }

        var (frames, lenses) = part.Contains();
        int? byFrames = frames == 0 ? null : FramesLeft / frames;
        int? byLenses = lenses == 0 ? null : LensesLeft / lenses;
        return byFrames is null ? byLenses : byLenses is null ? byFrames : Math.Min(byFrames.Value, byLenses.Value);
    }

    public bool IsUsedUp(GlassesPart part = GlassesPart.None) => PiecesLeft(part) <= 0 || MoneyLeft <= 0;
}

/// <summary>The limit above a benefit.</summary>
public sealed record LargerRoom(Guid Id, string Name, decimal? AmountLeft);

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
    public const string RuleVersion = "2026.5";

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
        if (service.Benefit?.IsUsedUp(service.Part) is true)
        {
            return No(CoverageReason.BenefitUsedUp);
        }

        if (insurer > 0 && facts.YearlyLeft <= 0)
        {
            return No(CoverageReason.YearlyLimitUsedUp);
        }

        return insurer > service.Benefit?.MoneyLeft || insurer > facts.YearlyLeft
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
