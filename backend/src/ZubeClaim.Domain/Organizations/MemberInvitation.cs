namespace ZubeClaim.Domain.Organizations;

/// <summary>
/// An offer to one insured person to see their own coverage and claims. It is tied to one insurance record and one
/// email. As with staff invitations, only a fingerprint of the secret link is kept.
/// </summary>
public sealed class MemberInvitation
{
    private MemberInvitation() { }

    public Guid Id { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid MemberId { get; private set; }
    public string Email { get; private set; } = null!;
    public byte[] TokenHash { get; private set; } = null!;
    public Guid InvitedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }

    public static MemberInvitation Create(
        InsuredMember member, string normalizedEmail, byte[] tokenHash, Guid invitedBy, DateTimeOffset now) =>
        member.UserId is not null
            ? throw new DomainRuleException("This person already has an account.")
            : new MemberInvitation
            {
                Id = Guid.CreateVersion7(now),
                InsurerId = member.InsurerId,
                MemberId = member.Id,
                Email = normalizedEmail,
                TokenHash = tokenHash,
                InvitedBy = invitedBy,
                CreatedAt = now,
                ExpiresAt = now + Invitation.Lifetime,
            };

    public bool CanBeAccepted(DateTimeOffset now) => AcceptedAt is null && now < ExpiresAt;
}
