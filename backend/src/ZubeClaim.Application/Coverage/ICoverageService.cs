using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Application.Coverage;

public sealed record PlanView(Guid Id, string Name, IReadOnlyList<PlanVersionView> Versions);
public sealed record PlanVersionView(
    Guid Id, int Number, PlanVersionStatus Status, DateOnly StartsOn, DateOnly EndsOn, decimal AnnualLimit,
    IReadOnlyList<PlanServiceView> Services, IReadOnlyList<PlanBenefitView> Benefits);
public sealed record PlanServiceView(
    Guid Id, string Code, string Description, bool IsCovered, decimal Price, decimal MemberPercent, int WaitingDays,
    decimal? MemberFixed, ServiceCategory Category, Guid? BenefitId, bool NeedsAuthorization, GlassesPart Part, bool AsksEye);
public sealed record NewPlanService(
    string Code, string Description, bool IsCovered, decimal Price, decimal MemberPercent, int WaitingDays,
    decimal? MemberFixed, ServiceCategory Category, Guid? BenefitId, bool NeedsAuthorization, GlassesPart Part, bool AsksEye);
public sealed record PlanBenefitView(Guid Id, string Code, string Name, decimal? AmountLimit, int? Times, int? EveryMonths, string? Exclusions,
    BenefitCounting Counting, int? MoneyMonths, Guid? LargerId, bool IsLarger, DateOnly? CountsFrom, IReadOnlyList<string> Continues);
public sealed record NewPlanBenefit(string Code, string Name, decimal? AmountLimit, int? Times, int? EveryMonths, string? Exclusions,
    BenefitCounting Counting, int? MoneyMonths, Guid? LargerId, bool IsLarger, bool ContinuesEarlierUse, IReadOnlyList<string> Continues);
public sealed record PartnerView(Guid Id, string Name);
public sealed record ContractView(Guid Id, Guid PartnerId, string PartnerName, DateOnly StartsOn, DateOnly? EndsOn);
public sealed record EnrollmentView(Guid Id, Guid MemberId, string PlanName, int VersionNumber, DateOnly StartsOn, DateOnly EndsOn);

/// <summary>What an insurer manages. Every method works only inside the actor's own insurer.</summary>
public interface ICoverageService
{
    Task<IReadOnlyList<PlanView>> ListPlansAsync(Actor actor, CancellationToken cancellationToken);
    Task<Guid> CreatePlanAsync(Actor actor, string name, CancellationToken cancellationToken);
    Task<Guid?> AddVersionAsync(Actor actor, Guid planId, DateOnly startsOn, DateOnly endsOn, decimal annualLimit, CancellationToken cancellationToken);
    Task<Guid?> AddServiceAsync(Actor actor, Guid versionId, NewPlanService service, CancellationToken cancellationToken);
    Task<bool> RemoveServiceAsync(Actor actor, Guid versionId, Guid serviceId, CancellationToken cancellationToken);
    Task<Guid?> AddBenefitAsync(Actor actor, Guid versionId, NewPlanBenefit benefit, CancellationToken cancellationToken);
    Task<bool> RemoveBenefitAsync(Actor actor, Guid versionId, Guid benefitId, CancellationToken cancellationToken);

    /// <summary>Fills an empty draft with the benefits and services of another version of the same insurer.</summary>
    Task<bool> CopyVersionAsync(Actor actor, Guid versionId, Guid fromVersionId, CancellationToken cancellationToken);
    /// <summary>Earlier use that this draft would forget, compared with the last published version of the same plan. Null when the draft is not found.</summary>
    Task<IReadOnlyList<string>?> ListForgottenAsync(Actor actor, Guid versionId, CancellationToken cancellationToken);

    /// <summary>Refuses when earlier use would be forgotten, unless the administrator accepts that on purpose.</summary>
    Task<bool> PublishAsync(Actor actor, Guid versionId, bool acceptRestarts, CancellationToken cancellationToken);
    Task<IReadOnlyList<PartnerView>> ListProvidersAsync(Actor actor, CancellationToken cancellationToken);
    Task<IReadOnlyList<ContractView>> ListContractsAsync(Actor actor, CancellationToken cancellationToken);
    Task<Guid?> CreateContractAsync(Actor actor, Guid providerId, DateOnly startsOn, DateOnly? endsOn, CancellationToken cancellationToken);
    Task<bool> EndContractAsync(Actor actor, Guid contractId, DateOnly endsOn, CancellationToken cancellationToken);
    Task<Guid> AddMemberAsync(Actor actor, string memberNumber, string displayName, DateOnly dateOfBirth, CancellationToken cancellationToken);
    Task<IReadOnlyList<EnrollmentView>> ListEnrollmentsAsync(Actor actor, CancellationToken cancellationToken);
    Task<Guid?> EnrollAsync(Actor actor, Guid memberId, Guid versionId, DateOnly startsOn, DateOnly endsOn, CancellationToken cancellationToken);
    Task<bool> EndEnrollmentAsync(Actor actor, Guid enrollmentId, DateOnly endsOn, CancellationToken cancellationToken);
}

public sealed record EligibilityQuestion(
    Guid InsurerId, string MemberNumber, DateOnly DateOfBirth, DateOnly ServiceDate, string ServiceCode);

/// <summary>All a provider learns: the answer, why, the plan's name and what the member pays.</summary>
public sealed record EligibilityAnswer(
    Guid CheckId, CoverageOutcome Outcome, CoverageReason Reason, string? PlanName, decimal? MemberShare, DateTimeOffset ValidUntil, bool IsPartlyUsed,
    bool NeedsAuthorization);

public enum EligibilityStatus
{
    Answered,

    /// <summary>The provider has no contract with this insurer today, so it learns nothing.</summary>
    NoContract,

    /// <summary>Too many people could not be confirmed, which looks like guessing.</summary>
    TooManyUnconfirmed,

    /// <summary>The clinic has opened very many overviews within an hour.</summary>
    TooManyOverviews,
}

public sealed record EligibilityResult(EligibilityStatus Status, EligibilityAnswer? Answer = null);

/// <summary>One service of one confirmed person's plan. Never when or where a benefit was used (ADR-034).</summary>
public sealed record OverviewService(string Code, string Description, ServiceCategory Category, CoverageDecision Decision,
    decimal PriceLimit, decimal MemberPercent, decimal? MemberFixed, BenefitRoom? Benefit, string? Exclusions, bool NeedsAuthorization,
    GlassesPart Part, bool AsksEye);
public sealed record OverviewAnswer(Guid CheckId, CoverageOutcome Outcome, CoverageReason Reason, string? PlanName,
    decimal? YearlyLimit, decimal? YearlyLeft, DateTimeOffset ValidUntil, IReadOnlyList<OverviewService> Services);
public sealed record OverviewResult(EligibilityStatus Status, OverviewAnswer? Answer = null);
public sealed record OverviewQuestion(Guid InsurerId, string MemberNumber, DateOnly DateOfBirth, DateOnly ServiceDate);

public interface IEligibilityService
{
    /// <summary>Insurers this provider has a contract with today.</summary>
    Task<IReadOnlyList<PartnerView>> ListInsurersAsync(Actor actor, CancellationToken cancellationToken);

    /// <summary>All benefits of one confirmed person. The question is recorded before anything is answered.</summary>
    Task<OverviewResult> OverviewAsync(Actor actor, OverviewQuestion question, CancellationToken cancellationToken);

    Task<EligibilityResult> CheckAsync(Actor actor, EligibilityQuestion question, CancellationToken cancellationToken);
}
