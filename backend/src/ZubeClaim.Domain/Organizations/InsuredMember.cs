namespace ZubeClaim.Domain.Organizations;

/// <summary>
/// A person covered by one insurer. Phase 02 keeps only what is needed to prove separation;
/// plans and enrollment dates arrive in Phase 03. Fictional people only.
/// </summary>
public sealed class InsuredMember
{
    private InsuredMember() { }

    public Guid Id { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid? UserId { get; private set; }
    public string MemberNumber { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;

    public static InsuredMember Create(
        Guid insurerId, string memberNumber, string displayName, Guid? userId, DateTimeOffset now) => new()
        {
            Id = Guid.CreateVersion7(now),
            InsurerId = insurerId,
            MemberNumber = memberNumber,
            DisplayName = displayName,
            UserId = userId,
        };
}
