namespace ZubeClaim.Domain.Organizations;

public enum MembershipStatus
{
    Active,
    Suspended,
}

/// <summary>Connects one user to one organization with one role.</summary>
public sealed class StaffMembership
{
    private StaffMembership() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public StaffRole Role { get; private set; }
    public MembershipStatus Status { get; private set; }

    /// <summary>Only for clinic staff. Everybody else has none.</summary>
    public ClinicDuties Duties { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public static StaffMembership Create(
        Guid userId, Guid organizationId, OrganizationType type, StaffRole role, DateTimeOffset now, ClinicDuties? duties = null)
    {
        RequireFit(role, type);
        return new StaffMembership
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            OrganizationId = organizationId,
            Role = role,
            Status = MembershipStatus.Active,
            Duties = DutyRules.Require(role, duties ?? DutyRules.ToStartWith(role)),
            CreatedAt = now,
        };
    }

    public void Change(Guid changedBy, OrganizationType type, StaffRole role, MembershipStatus status, ClinicDuties? duties = null)
    {
        if (changedBy == UserId)
        {
            throw new DomainRuleException("You cannot change your own role or access.");
        }

        RequireFit(role, type);
        Duties = DutyRules.Require(role, duties ?? Duties);
        Role = role;
        Status = status;
    }

    private static void RequireFit(StaffRole role, OrganizationType type)
    {
        if (!role.BelongsTo(type))
        {
            throw new DomainRuleException("This role does not belong to this kind of organization.");
        }
    }
}
