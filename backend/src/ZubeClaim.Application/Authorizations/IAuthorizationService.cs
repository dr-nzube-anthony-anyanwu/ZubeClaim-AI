using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Application.Authorizations;

public sealed record AuthorizableService(string Code, string Description, decimal Price, bool AsksEye);
public sealed record RequestedService(string ServiceCode, int Quantity, decimal UnitPrice, EyeSide Eye = EyeSide.NotStated);
public sealed record NewAuthorization(Guid EligibilityCheckId, string Reason, string? LateReason, IReadOnlyList<RequestedService> Services, Guid? VisitId = null);

public sealed record AuthorizationSummary(Guid Id, string Partner, string MemberNumber, DateOnly TreatmentDate, AuthorizationState State, bool IsLate,
    string? Code, DateOnly? ValidUntil, DateOnly? ClaimBy, bool IsExpired, bool IsUsed, bool IsMine, DateTimeOffset CreatedAt,
    AnswerClock? Clock, bool IsTreated);

/// <summary>Most, Suggested, Finding and Benefit are for the insurer only. Units and amounts exist once there is a decision.</summary>
public sealed record AuthorizationLineView(Guid Id, string ServiceCode, string Description, int Quantity, decimal UnitPrice, decimal Amount,
    CoverageReason? Finding, decimal? Most, decimal? Suggested, BenefitRoom? Benefit, EyeSide Eye, GlassesPart? Part);
public sealed record AuthorizedLineView(Guid LineId, int Units, decimal Allowed, decimal MemberPays, decimal InsurerPays);
public sealed record AuthorizationDecisionView(int Round, AuthorizationState Outcome, string? Note, decimal InsurerPays, DateTimeOffset DecidedAt,
    bool NeedsSecondApproval, bool? SecondReviewerAgreed, string? SecondReviewerNote, bool ByMe, IReadOnlyList<AuthorizedLineView> Lines);
public sealed record AuthorizationEventView(AuthorizationState State, string? Note, bool ByUs, DateTimeOffset At);
public sealed record AuthorizationView(AuthorizationSummary Summary, string PlanName, int Version, string Reason, string? LateReason, DateOnly? ValidFrom,
    Guid? ClaimId, decimal? LimitLeft, IReadOnlyList<AuthorizationLineView> Lines, IReadOnlyList<AuthorizationDecisionView> Decisions,
    IReadOnlyList<AuthorizationEventView> History, IReadOnlyList<AuthorizationOverlap> Overlaps,
    IReadOnlyList<TreatmentNoteView> Treated, IReadOnlyList<AuthorizationFileView> Files, WithdrawalView? Withdrawal, bool CanWithdraw);

/// <summary>For the reviewer: something that may be asked for twice. It says nothing about why.</summary>
public sealed record AuthorizationOverlap(string ServiceCode, Guid? OtherRequest, DateOnly? OtherTreatment);

/// <summary>
/// Asking before treatment. Null or false means "not found", which is also the answer for a request that belongs to someone else.
/// A step that is not possible right now throws ClaimConflictException.
/// </summary>
public interface IAuthorizationService
{
    Task<IReadOnlyList<AuthorizationSummary>> ListAsync(Actor actor, CancellationToken cancellationToken);
    Task<AuthorizationView?> GetAsync(Actor actor, Guid authorizationId, CancellationToken cancellationToken);

    /// <summary>What can be requested after this clinic's own recent check of a person.</summary>
    Task<IReadOnlyList<AuthorizableService>> ListServicesAsync(Actor actor, Guid eligibilityCheckId, CancellationToken cancellationToken);
    Task<Guid?> RequestAsync(Actor actor, NewAuthorization request, Guid creationKey, CancellationToken cancellationToken);
    Task<bool> AnswerAsync(Actor actor, Guid authorizationId, int version, string answer, CancellationToken cancellationToken);
    Task<bool> CancelAsync(Actor actor, Guid authorizationId, int version, CancellationToken cancellationToken);

    Task<bool> TakeAsync(Actor actor, Guid authorizationId, int version, CancellationToken cancellationToken);
    Task<bool> ReleaseAsync(Actor actor, Guid authorizationId, int version, CancellationToken cancellationToken);
    Task<bool> AskAsync(Actor actor, Guid authorizationId, int version, string question, CancellationToken cancellationToken);
    Task<bool> DecideAsync(Actor actor, Guid authorizationId, int version, IReadOnlyDictionary<Guid, decimal> amounts, string? note, CancellationToken cancellationToken);
    Task<bool> ConfirmAsync(Actor actor, Guid authorizationId, int version, bool agreed, string? note, CancellationToken cancellationToken);

    Task<int> GetValidDaysAsync(Actor actor, CancellationToken cancellationToken);
    Task SetValidDaysAsync(Actor actor, int days, CancellationToken cancellationToken);
}
