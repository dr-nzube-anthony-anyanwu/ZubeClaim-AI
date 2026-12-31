using ZubeClaim.Application.Coverage;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Visits;

namespace ZubeClaim.Application.Visits;

public sealed record VisitSummary(Guid Id, string Insurer, string MemberNumber, DateOnly ServiceDate, VisitState State, bool IsUsable, decimal Total, DateTimeOffset CreatedAt);
public sealed record VisitLineView(Guid Id, string ServiceCode, string Description, int Quantity, decimal UnitPrice, decimal Amount, EyeSide Eye);
public sealed record VisitRequestView(Guid Id, AuthorizationState State, string? Code, DateOnly? ValidUntil, IReadOnlyList<string> Services, IReadOnlyList<Guid> LineIds, bool IsOver, bool IsTreated);
public sealed record VisitClaimView(Guid Id, ClaimState State);
public sealed record VisitView(Guid Id, string Insurer, string MemberNumber, string PlanName, DateOnly ServiceDate, DateOnly LastDay, VisitState State, bool IsUsable, int Version,
    DateTimeOffset CheckedUntil, string? ReferredBy, DateOnly? ReferredOn, IReadOnlyList<VisitLineView> Lines, IReadOnlyList<VisitRequestView> Requests, VisitClaimView? Claim);

/// <summary>A service of the patient's plan, for choosing instead of typing. Without prices: those need two-step sign-in (ADR-034).</summary>
public sealed record VisitServiceView(string Code, string Description, ServiceCategory Category, bool IsCovered, bool NeedsAuthorization, bool AsksEye);
public sealed record NewVisitLine(string ServiceCode, int Quantity, decimal UnitPrice, EyeSide Eye);
public sealed record VisitContent(string? ReferredBy, DateOnly? ReferredOn, IReadOnlyList<NewVisitLine> Lines);

/// <summary>
/// Connects the check, the requests and the claim of one day. Null or false means "not found", which is also the answer for another clinic's visit.
/// </summary>
public interface IVisitService
{
    Task<IReadOnlyList<VisitSummary>> ListAsync(Actor actor, CancellationToken cancellationToken);
    Task<VisitView?> GetAsync(Actor actor, Guid visitId, CancellationToken cancellationToken);
    Task<IReadOnlyList<VisitServiceView>?> ListServicesAsync(Actor actor, Guid visitId, CancellationToken cancellationToken);

    /// <summary>Opens a visit from a fresh coverage check, or returns the open one of the same patient and day.</summary>
    Task<Guid?> OpenAsync(Actor actor, Guid eligibilityCheckId, CancellationToken cancellationToken);
    Task<bool> SetContentAsync(Actor actor, Guid visitId, int version, VisitContent content, CancellationToken cancellationToken);

    /// <summary>Asks about cover again, without typing the patient's details. It is recorded like every other question.</summary>
    Task<EligibilityResult?> CheckAgainAsync(Actor actor, Guid visitId, int version, CancellationToken cancellationToken);

    /// <summary>Asks for an authorization with services of the visit.</summary>
    Task<Guid?> RequestAsync(Actor actor, Guid visitId, IReadOnlyList<Guid> lineIds, string reason, string? lateReason, Guid creationKey, CancellationToken cancellationToken);

    /// <summary>Makes the claim draft from the visit, with its approved authorizations. If there is a draft, it is returned; "again" fills it once more.</summary>
    Task<Guid?> PrepareClaimAsync(Actor actor, Guid visitId, bool again, CancellationToken cancellationToken);
    Task<bool> CloseAsync(Actor actor, Guid visitId, int version, CancellationToken cancellationToken);
}
