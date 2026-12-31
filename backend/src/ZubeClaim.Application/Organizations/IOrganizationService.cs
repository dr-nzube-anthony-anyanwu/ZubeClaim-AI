using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Application.Organizations;

public sealed record OrganizationView(Guid Id, OrganizationType Type, OrganizationStatus Status, string DisplayName);
public sealed record StaffView(Guid Id, string DisplayName, string Email, StaffRole Role, MembershipStatus Status, ClinicDuties Duties);
public sealed record InvitationView(Guid Id, string Email, StaffRole Role, DateTimeOffset ExpiresAt);
public sealed record InsuredMemberView(Guid Id, string MemberNumber, string DisplayName, bool HasAccount);
public sealed record MembershipView(Guid OrganizationId, string OrganizationName, OrganizationType Type, StaffRole Role, ClinicDuties Duties);

public enum ResetOutcome
{
    NotFound,

    /// <summary>The person also belongs elsewhere, so one organization may not take over the account.</summary>
    NotAllowed,
    Sent,
}

/// <summary>
/// Every method takes the confirmed actor. A record outside the actor's reach is reported as missing (null),
/// so a caller cannot learn that it exists.
/// </summary>
public interface IOrganizationService
{
    Task<IReadOnlyList<OrganizationView>> ListAsync(Actor actor, CancellationToken cancellationToken);
    Task<OrganizationView?> GetAsync(Actor actor, Guid organizationId, CancellationToken cancellationToken);
    Task<OrganizationView?> RenameAsync(Actor actor, Guid organizationId, string displayName, CancellationToken cancellationToken);
    Task<OrganizationView> CreateAsync(Actor actor, OrganizationType type, string displayName, string adminEmail, VerificationMethod verification, CancellationToken cancellationToken);

    /// <summary>For an organization that nobody has joined yet. It ends the earlier links. False means "not found".</summary>
    Task<bool> InviteFirstAdministratorAsync(Actor actor, Guid organizationId, string email, CancellationToken cancellationToken);
    Task<IReadOnlyList<StaffView>?> ListStaffAsync(Actor actor, Guid organizationId, CancellationToken cancellationToken);
    Task<bool> ChangeStaffAsync(Actor actor, Guid organizationId, Guid membershipId, StaffRole role, MembershipStatus status, ClinicDuties? duties, CancellationToken cancellationToken);
    Task<InvitationView?> InviteAsync(Actor actor, Guid organizationId, string email, StaffRole role, ClinicDuties? duties, CancellationToken cancellationToken);

    /// <summary>A clinic's administrator may give duties to themselves, because small clinics need it. It is recorded.</summary>
    Task SetOwnDutiesAsync(Actor actor, ClinicDuties duties, CancellationToken cancellationToken);
    Task<ResetOutcome> StartSignInResetAsync(Actor actor, Guid organizationId, Guid membershipId, CancellationToken cancellationToken);
    Task<IReadOnlyList<InsuredMemberView>> ListInsuredMembersAsync(Actor actor, CancellationToken cancellationToken);
    Task<InsuredMemberView?> GetInsuredMemberAsync(Actor actor, Guid memberId, CancellationToken cancellationToken);

    /// <summary>Sends an insured person a link to their own coverage and claims. False means "not found".</summary>
    Task<bool> InviteMemberAsync(Actor actor, Guid memberId, string email, CancellationToken cancellationToken);
    Task<bool> RemoveMemberAccountAsync(Actor actor, Guid memberId, CancellationToken cancellationToken);
    Task<IReadOnlyList<MembershipView>> ListOwnMembershipsAsync(Guid userId, CancellationToken cancellationToken);
}
