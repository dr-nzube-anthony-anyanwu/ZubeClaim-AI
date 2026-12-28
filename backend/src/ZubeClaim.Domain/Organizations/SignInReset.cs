namespace ZubeClaim.Domain.Organizations;

/// <summary>
/// Lets one member of staff choose a new password and set up a new phone. An administrator starts it,
/// but the secret link goes to the person, never to the administrator.
/// </summary>
public sealed class SignInReset
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    private SignInReset() { }

    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid UserId { get; private set; }
    public byte[] TokenHash { get; private set; } = null!;
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? UsedAt { get; private set; }

    public static SignInReset Create(Guid organizationId, Guid userId, byte[] tokenHash, Guid createdBy, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        OrganizationId = organizationId,
        UserId = userId,
        TokenHash = tokenHash,
        CreatedBy = createdBy,
        CreatedAt = now,
        ExpiresAt = now + Lifetime,
    };
}
