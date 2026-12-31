using ZubeClaim.Application.Security;
using ZubeClaim.Application.Visits;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Application.Portals;

public sealed record MyCoverageView(Guid EnrollmentId, string Insurer, string MemberNumber, string MemberName, string PlanName,
    DateOnly StartsOn, DateOnly EndsOn, decimal AnnualLimit, decimal Used, decimal Held, IReadOnlyList<MyServiceView> Services, IReadOnlyList<MyBenefitView> Benefits);
public sealed record MyBenefitView(string Name, decimal? AmountLimit, decimal? AmountLeft, int? Times, int? EveryMonths, int? UnitsLeft,
    DateOnly? FreeAgainOn, string? Exclusions, BenefitCounting Counting, int? MoneyMonths, bool IsLarger, int? FramesLeft, int? LensesLeft, string? Larger);
public sealed record MyCoverCheckView(string Clinic, string Insurer, DateTimeOffset At, bool AllBenefits);
public sealed record MyServiceView(string Description, bool IsCovered, decimal MemberPercent, int WaitingDays, decimal? MemberFixed,
    ServiceCategory Category, string? Benefit, decimal? AmountLimit, int? Times, int? EveryMonths, string? Exclusions, bool NeedsAuthorization,
    BenefitCounting? Counting, int? MoneyMonths);
public sealed record MyAuthorizationLineView(string Description, int Quantity, int? Units, decimal? Allowed, decimal? MemberPays, EyeSide Eye);
public sealed record MyAuthorizationView(Guid Id, string Clinic, string Insurer, DateOnly TreatmentDate, AuthorizationState State, string? Code, DateOnly? ValidUntil,
    string? Note, bool IsUsed, bool IsOver, DateTimeOffset RequestedAt, IReadOnlyList<MyAuthorizationLineView> Lines);
public sealed record MyQuotationView(Guid Id, string Clinic, string Insurer, DateOnly ServiceDate, DateTimeOffset MadeAt, DateTimeOffset ValidUntil, bool IsCurrent, int? ChosenOption,
    IReadOnlyList<QuotedOptionView> Options);
public sealed record MyClaimSummary(Guid Id, string Clinic, string Insurer, string PlanName, DateOnly ServiceDate, ClaimState State,
    int Version, decimal Total, bool ClinicAccepted);
public sealed record MyClaimLineView(string Description, int Quantity, decimal Amount, EyeSide Eye);
public sealed record MyDecisionView(int Number, ClaimState Outcome, DecisionReason Reason, string? Note, decimal Submitted,
    decimal Allowed, decimal MemberPays, decimal InsurerPays, DateTimeOffset At);
public sealed record MyPaymentView(bool IsReversal, decimal Amount, DateTimeOffset At);
/// <summary>ByMe is the reader. Otherwise the patient or a parent or guardian may have acted, and nobody is named.</summary>
public sealed record MyStepView(ClaimState State, bool ByMe, bool ByMember, bool ByGuardian, DateTimeOffset At);
/// <summary>LastDay is the day before the 18th birthday.</summary>
public sealed record MyChildView(Guid Id, string Name, string MemberNumber, string Insurer, GuardianRelation Relation, DateOnly LastDay);
public sealed record MyClaimView(MyClaimSummary Claim, IReadOnlyList<MyClaimLineView> Lines, IReadOnlyList<MyDecisionView> Decisions,
    IReadOnlyList<MyPaymentView> Payments, IReadOnlyList<MyStepView> Steps);

/// <summary>
/// What an insured person may see: only their own records, and never documents, reviewer names or internal steps.
/// The database prepares these views itself, so a mistake here cannot reveal more (ADR-024).
/// </summary>
public interface IMemberPortal
{
    Task<bool> IsMemberAsync(Guid userId, CancellationToken cancellationToken);
    /// <summary>Children this person may see today, as a verified parent or guardian.</summary>
    Task<IReadOnlyList<MyChildView>> ListChildrenAsync(Actor actor, CancellationToken cancellationToken);

    /// <summary>With a child's ID, this and the next questions are about that child. Without a valid link they find nothing.</summary>
    Task<IReadOnlyList<MyCoverageView>> ListCoverageAsync(Actor actor, Guid? childId, CancellationToken cancellationToken);
    /// <summary>Clinics that asked about this person in the last 12 months.</summary>
    Task<IReadOnlyList<MyCoverCheckView>> ListChecksAsync(Actor actor, Guid? childId, CancellationToken cancellationToken);
    /// <summary>What clinics asked the insurer to agree to before treatment, and the answers.</summary>
    Task<IReadOnlyList<MyAuthorizationView>> ListAuthorizationsAsync(Actor actor, Guid? childId, CancellationToken cancellationToken);

    /// <summary>The newest estimate of each visit in the last 90 days.</summary>
    Task<IReadOnlyList<MyQuotationView>> ListQuotationsAsync(Actor actor, Guid? childId, CancellationToken cancellationToken);
    Task<IReadOnlyList<MyClaimSummary>> ListClaimsAsync(Actor actor, Guid? childId, CancellationToken cancellationToken);
    Task<MyClaimView?> GetClaimAsync(Actor actor, Guid? childId, Guid claimId, CancellationToken cancellationToken);
    Task<bool> AppealAsync(Actor actor, Guid? childId, Guid claimId, int version, string reason, CancellationToken cancellationToken);
}

public enum DashboardKey
{
    OpenVisits,
    OutsideToCheck,
    Drafts,
    QuestionsForUs,
    DecisionsToAccept,
    AuthorizationQuestions,
    NoAnswerInTime,
    AuthorizationsToUse,
    WithInsurer,
    Refused,
    AwaitingPayment,
    NewClaims,
    Appeals,
    MyReviews,
    SecondApprovals,
    MyAuthorizationReviews,
    NewAuthorizations,
    OverdueRequests,
    AuthorizationSecondApprovals,
    ReadyToPay,
    ToAuthorize,
    PaymentsWithoutAnswer,
    Members,
    EnrolledToday,
    OpenClaims,
    AnsweredInTime,
    HintsUseful,
    HintsNotUseful,
    DecisionsJustBelowLimit,
    Paid,
}

/// <summary>One number on a home page. ForMe marks work this person can do now.</summary>
public sealed record DashboardTile(DashboardKey Key, bool ForMe, int Count, decimal? Amount = null);
public sealed record AuditLine(DateTimeOffset At, string Action, string Who, bool Succeeded, string? Detail);

public interface IInsightService
{
    Task<IReadOnlyList<DashboardTile>> GetDashboardAsync(Actor actor, CancellationToken cancellationToken);
    /// <summary>The newest entries of the person's own organization, older than the given moment.</summary>
    Task<IReadOnlyList<AuditLine>> ListAuditAsync(Actor actor, DateTimeOffset? before, string? area, CancellationToken cancellationToken);
}

public sealed record PlatformOrganizationView(Guid Id, string Name, OrganizationType Type, OrganizationStatus Status, DateTimeOffset CreatedAt, long Staff, long Claims);
public sealed record PlatformHealthView(long SignInsToday, long RefusedSignInsToday, long ResetsThisWeek, long PaymentsWithoutAnswer, long DocumentsWaiting,
    long ModelCallsToday, int ModelCallsPerDay, decimal ModelUsdTotal, decimal ModelUsdLimit);
public sealed record PlatformView(IReadOnlyList<PlatformOrganizationView> Organizations, PlatformHealthView Health);

/// <summary>Totals about organizations. The operator never reaches a person's record, a claim or a document.</summary>
public interface IPlatformService
{
    Task<PlatformView> GetAsync(Actor actor, CancellationToken cancellationToken);
    Task<bool> SetStatusAsync(Actor actor, Guid organizationId, OrganizationStatus status, CancellationToken cancellationToken);
    /// <summary>Starts a sign-in reset for an organization's only administrator. The link goes to that person.</summary>
    Task<bool> ResetOnlyAdministratorAsync(Actor actor, Guid organizationId, CancellationToken cancellationToken);
}
