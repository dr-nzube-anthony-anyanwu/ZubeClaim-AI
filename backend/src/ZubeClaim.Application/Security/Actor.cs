using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Application.Security;

/// <summary>
/// The person behind the current request, as confirmed by the server on this request.
/// Nothing here comes from a value the browser can edit.
/// </summary>
public sealed record Actor(Guid UserId, Guid SessionId, bool UsedTwoSteps, ActiveOrganization? Organization)
{
    /// <summary>True when the role needs two-step sign-in and this session did not use it.</summary>
    public bool MustSetUpTwoSteps => Organization is { } active && active.Role.RequiresTwoStepSignIn() && !UsedTwoSteps;
}

public sealed record ActiveOrganization(Guid Id, OrganizationType Type, StaffRole Role);

public interface IActorAccessor
{
    /// <summary>Null when nobody is signed in.</summary>
    Actor? Current { get; }
}
