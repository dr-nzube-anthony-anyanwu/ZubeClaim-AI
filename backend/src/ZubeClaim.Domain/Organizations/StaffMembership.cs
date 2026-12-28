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
    public DateTimeOffset CreatedAt { get; private set; }

    public static StaffMembership Create(
        Guid userId, Guid organizationId, OrganizationType type, StaffRole role, DateTimeOffset now)
    {
        RequireFit(role, type);
        return new StaffMembership
        {
            Id = Guid.CreateVersion7(now),
            UserId = userId,
            OrganizationId = organizationId,
            Role = role,
            Status = MembershipStatus.Active,
            CreatedAt = now,
        };
    }

    public void Change(Guid changedBy, OrganizationType type, StaffRole role, MembershipStatus status)
    {
        if (changedBy == UserId)
        {
            throw new DomainRuleException("You cannot change your own role or access.");
        }

        RequireFit(role, type);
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
