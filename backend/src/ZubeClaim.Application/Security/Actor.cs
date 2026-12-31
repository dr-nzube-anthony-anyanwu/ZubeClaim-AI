using ZubeClaim.Domain;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Application.Security;

/// <summary>
/// The person behind the current request, as confirmed by the server on this request.
/// Nothing here comes from a value the browser can edit.
/// </summary>
public sealed record Actor(Guid UserId, Guid SessionId, bool UsedTwoSteps, ActiveOrganization? Organization)
{
    /// <summary>True when the role needs two-step sign-in and this session did not use it.</summary>
    public bool MustSetUpTwoSteps => Organization is { } active && active.Role.RequiresTwoStepSignIn(active.Duties) && !UsedTwoSteps;

    /// <summary>The clinic, if this person has one of these duties there and has finished signing in. The database checks the duty again.</summary>
    public ActiveOrganization RequireDuty(ClinicDuties duties) =>
        Organization is { Type: OrganizationType.Provider } clinic && !MustSetUpTwoSteps && clinic.Duties.HasAny(duties)
            ? clinic
            : throw new DomainRuleException("This needs another duty at the clinic. Your administrator gives duties.");
}

public sealed record ActiveOrganization(Guid Id, OrganizationType Type, StaffRole Role, ClinicDuties Duties = ClinicDuties.None);

public interface IActorAccessor
{
    /// <summary>Null when nobody is signed in.</summary>
    Actor? Current { get; }
}
