using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Application.Claims;

public sealed record ClaimSummary(
    Guid Id, string Partner, string MemberNumber, DateOnly ServiceDate, ClaimState State, decimal Total, bool IsMine, DateTimeOffset CreatedAt);
public sealed record ClaimLineView(Guid Id, string ServiceCode, string Description, int Quantity, decimal UnitPrice, decimal Amount,
    CoverageReason? Finding, decimal? Most, decimal? Suggested, BenefitRoom? Benefit, EyeSide Eye, GlassesPart? Part, Guid? AuthorizationId);
public sealed record ClaimRevisionView(int Number, string? Note, decimal Total, DateTimeOffset? SubmittedAt, IReadOnlyList<ClaimLineView> Lines);
public sealed record ClaimDocumentView(Guid Id, int Revision, string FileName, int Size, ScanStatus Scan, bool CanRemove);
public sealed record ClaimDecisionView(int Round, ClaimState Outcome, DecisionReason Reason, string? Note,
    decimal Submitted, decimal Allowed, decimal MemberPays, decimal InsurerPays, DateTimeOffset DecidedAt,
    bool NeedsSecondApproval, bool? SecondReviewerAgreed, string? SecondReviewerNote, bool ByMe);
public sealed record ClaimPaymentView(bool IsReversal, decimal Amount, string Reference, DateTimeOffset CompletedAt);
public sealed record ClaimEventView(ClaimState State, int Revision, string? Note, bool ByUs, bool ByMember, bool ByGuardian, DateTimeOffset At);
public sealed record LinkedAuthorization(Guid Id, string Code, DateOnly ValidUntil);

/// <summary>The linked authorizations, the services that need one but have none that fits, and the services for which the clinic must choose between two.</summary>
public sealed record ClaimAuthorizationView(IReadOnlyList<LinkedAuthorization> Linked, IReadOnlyList<string> Missing, IReadOnlyList<string> Choose);
public sealed record UsableAuthorization(Guid Id, string Code, DateOnly TreatmentDate, DateOnly ValidUntil);
public sealed record ClaimView(Guid Id, string Partner, string MemberNumber, string PlanName, DateOnly ServiceDate, ClaimState State, int Version, bool IsMine,
    decimal? LimitLeft, IReadOnlyList<ClaimRevisionView> Revisions, IReadOnlyList<ClaimDocumentView> Documents,
    IReadOnlyList<ClaimDecisionView> Decisions, IReadOnlyList<ClaimEventView> History, bool IsAccepted, IReadOnlyList<ClaimPaymentView> Payments,
    ClaimAuthorizationView Authorization, Guid? VisitId);
public sealed record NewClaimLine(string ServiceCode, string Description, int Quantity, decimal UnitPrice, EyeSide Eye = EyeSide.NotStated, Guid? AuthorizationId = null);
/// <summary>About a claim or about an authorization, never both.</summary>
public sealed record NoticeView(Guid Id, Guid? ClaimId, ClaimState? State, Guid? AuthorizationId, AuthorizationState? AuthorizationState, DateTimeOffset CreatedAt, bool IsRead);
public sealed record DocumentContent(string FileName, string ContentType, byte[] Bytes);

/// <summary>What billing sees of a claim: amounts and decisions. No services, notes, reasons or documents.</summary>
public sealed record ClaimMoneyView(Guid Id, string Partner, string MemberNumber, DateOnly ServiceDate, ClaimState State, int Version, decimal Total, bool IsAccepted,
    IReadOnlyList<ClaimMoneyDecision> Decisions, IReadOnlyList<ClaimPaymentView> Payments);
public sealed record ClaimMoneyDecision(int Number, ClaimState Outcome, decimal Submitted, decimal Allowed, decimal MemberPays, decimal InsurerPays, DateTimeOffset At);

/// <summary>
/// The whole life of a claim. Null or false means "not found", which is also the answer for a claim that belongs
/// to someone else. A step that is not possible right now throws ClaimConflictException.
/// </summary>
public interface IClaimService
{
    Task<ClaimMoneyView?> GetMoneyAsync(Actor actor, Guid claimId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ClaimSummary>> ListAsync(Actor actor, CancellationToken cancellationToken);
    Task<ClaimView?> GetAsync(Actor actor, Guid claimId, CancellationToken cancellationToken);

    Task<Guid?> CreateAsync(Actor actor, Guid eligibilityCheckId, Guid creationKey, CancellationToken cancellationToken);
    Task<bool> SetContentAsync(Actor actor, Guid claimId, int version, string? note, IReadOnlyList<NewClaimLine> lines, CancellationToken cancellationToken);
    /// <summary>Approved authorizations that fit this claim and that no other claim uses.</summary>
    Task<IReadOnlyList<UsableAuthorization>?> ListAuthorizationsAsync(Actor actor, Guid claimId, CancellationToken cancellationToken);
    /// <summary>Links an authorization, or removes its link. A claim can have several; each belongs to one claim only.</summary>
    Task<bool> UseAuthorizationAsync(Actor actor, Guid claimId, int version, Guid authorizationId, bool remove, CancellationToken cancellationToken);
    Task<bool> SubmitAsync(Actor actor, Guid claimId, int revision, CancellationToken cancellationToken);
    Task<bool> CancelAsync(Actor actor, Guid claimId, int version, CancellationToken cancellationToken);
    Task<bool> AppealAsync(Actor actor, Guid claimId, int version, string reason, CancellationToken cancellationToken);

    Task<bool> AcceptAsync(Actor actor, Guid claimId, int version, CancellationToken cancellationToken);

    Task<bool> TakeAsync(Actor actor, Guid claimId, int version, CancellationToken cancellationToken);
    Task<bool> ReleaseAsync(Actor actor, Guid claimId, int version, CancellationToken cancellationToken);
    Task<bool> AskForInformationAsync(Actor actor, Guid claimId, int version, string question, CancellationToken cancellationToken);
    Task<bool> DecideAsync(Actor actor, Guid claimId, int version, IReadOnlyDictionary<Guid, decimal> amounts,
        DecisionReason reason, string? note, CancellationToken cancellationToken);

    /// <summary>A second reviewer agrees with a large decision, or sends it back.</summary>
    Task<bool> ConfirmAsync(Actor actor, Guid claimId, int version, bool agreed, string? note, CancellationToken cancellationToken);

    Task<ClaimDocumentView?> AddDocumentAsync(Actor actor, Guid claimId, string fileName, byte[] content, CancellationToken cancellationToken);
    Task<ScanStatus?> ScanDocumentAsync(Actor actor, Guid claimId, Guid documentId, CancellationToken cancellationToken);
    Task<bool> RemoveDocumentAsync(Actor actor, Guid claimId, Guid documentId, CancellationToken cancellationToken);
    Task<DocumentContent?> OpenDocumentAsync(Actor actor, Guid claimId, Guid documentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<NoticeView>> ListNoticesAsync(Actor actor, CancellationToken cancellationToken);
    Task<bool> ReadNoticeAsync(Actor actor, Guid noticeId, CancellationToken cancellationToken);
}

public enum ScanAnswer
{
    Clean,
    Infected,

    /// <summary>No trustworthy answer. The file stays locked.</summary>
    Unavailable,
}

public interface IVirusScanner
{
    Task<ScanAnswer> ScanAsync(ReadOnlyMemory<byte> content, CancellationToken cancellationToken);
}

/// <summary>Keeps document bytes encrypted and outside anything the website serves.</summary>
public interface IDocumentStore
{
    Task SaveAsync(Guid documentId, byte[] content, CancellationToken cancellationToken);
    Task<byte[]?> ReadAsync(Guid documentId, CancellationToken cancellationToken);
    void Delete(Guid documentId);
}
