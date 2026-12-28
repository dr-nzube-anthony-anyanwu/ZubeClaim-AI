namespace ZubeClaim.Infrastructure.Identity;

/// <summary>
/// A sign-in, kept on the server. The browser holds only its ID inside an encrypted cookie,
/// so ending it here ends it everywhere at once.
/// </summary>
public sealed class UserSession
{
    public static readonly TimeSpan IdleLimit = TimeSpan.FromMinutes(30);
    public static readonly TimeSpan TotalLimit = TimeSpan.FromHours(8);

    private UserSession() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public bool UsedTwoSteps { get; private set; }
    public Guid? ActiveOrganizationId { get; set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastSeenAt { get; private set; }
    public DateTimeOffset? EndedAt { get; private set; }

    public static UserSession Start(Guid userId, bool usedTwoSteps, Guid? activeOrganizationId, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        UsedTwoSteps = usedTwoSteps,
        ActiveOrganizationId = activeOrganizationId,
        CreatedAt = now,
        LastSeenAt = now,
    };

    public bool IsValid(DateTimeOffset now) =>
        EndedAt is null && now - LastSeenAt < IdleLimit && now - CreatedAt < TotalLimit;

    public void Seen(DateTimeOffset now) => LastSeenAt = now;

    public void End(DateTimeOffset now) => EndedAt ??= now;
}
