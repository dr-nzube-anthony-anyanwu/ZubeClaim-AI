namespace ZubeClaim.Domain.Organizations;

/// <summary>
/// An offer to join one organization with one role. Only a fingerprint (hash) of the secret link is kept,
/// so someone who reads the database cannot use it.
/// </summary>
public sealed class Invitation
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(3);

    private Invitation() { }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string Email { get; private set; } = null!;
    public StaffRole Role { get; private set; }
    public ClinicDuties Duties { get; private set; }
    public byte[] TokenHash { get; private set; } = null!;
    public Guid? InvitedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }

    public static Invitation Create(Organization organization, string normalizedEmail, StaffRole role,
        byte[] tokenHash, Guid? invitedBy, DateTimeOffset now, ClinicDuties? duties = null)
    {
        if (!role.BelongsTo(organization.Type))
        {
            throw new DomainRuleException("This role does not belong to this kind of organization.");
        }

        return new Invitation
        {
            Id = Guid.CreateVersion7(now),
            OrganizationId = organization.Id,
            Email = normalizedEmail,
            Role = role,
            Duties = DutyRules.Require(role, duties ?? DutyRules.ToStartWith(role)),
            TokenHash = tokenHash,
            InvitedBy = invitedBy,
            CreatedAt = now,
            ExpiresAt = now + Lifetime,
        };
    }

    public bool CanBeAccepted(DateTimeOffset now) => AcceptedAt is null && now < ExpiresAt;

    public void Accept(DateTimeOffset now)
    {
        if (!CanBeAccepted(now))
        {
            throw new DomainRuleException("This invitation is not valid.");
        }

        AcceptedAt = now;
    }
}
