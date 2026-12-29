using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Application.Organizations;

/// <summary>For the operator only. SimilarName warns about an organization that may be the same, or pretend to be.</summary>
public sealed record AccessRequestView(Guid Id, OrganizationType Type, string OrganizationName, string? City, string? ContactName, string? JobTitle,
    string? Email, AccessRequestState State, DateTimeOffset CreatedAt, DateTimeOffset? DecidedAt, VerificationMethod? Verification,
    AccessRefusal? Refusal, string? SimilarName);

public interface IAccessRequestService
{
    /// <summary>False when the list is full. A repeated request also answers true, so nobody learns who asked before.</summary>
    Task<bool> SendAsync(AccessRequestForm form, CancellationToken cancellationToken);
    Task<IReadOnlyList<AccessRequestView>> ListAsync(Actor actor, CancellationToken cancellationToken);

    /// <summary>Creates the organization and invites its first administrator, all or nothing. False means "not found".</summary>
    Task<bool> ApproveAsync(Actor actor, Guid requestId, VerificationMethod verification, CancellationToken cancellationToken);
    Task<bool> RefuseAsync(Actor actor, Guid requestId, AccessRefusal reason, CancellationToken cancellationToken);
}
