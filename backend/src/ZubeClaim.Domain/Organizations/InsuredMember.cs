using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Domain.Organizations;

/// <summary>
/// A person known to one insurer. Enrollments say which plan covers them and when. Fictional people only.
/// </summary>
public sealed class InsuredMember
{
    private InsuredMember() { }

    public Guid Id { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid? UserId { get; private set; }
    public string MemberNumber { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public DateOnly DateOfBirth { get; private set; }

    public static InsuredMember Create(
        Guid insurerId, string memberNumber, string displayName, DateOnly dateOfBirth, Guid? userId, DateTimeOffset now) => new()
        {
            Id = Guid.CreateVersion7(now),
            InsurerId = insurerId,
            MemberNumber = ServiceCode.Require(memberNumber),
            DisplayName = PlainText.Require(displayName, "name", 100),
            DateOfBirth = dateOfBirth <= BusinessCalendar.Today(now) && dateOfBirth.Year >= 1900
                ? dateOfBirth
                : throw new DomainRuleException("The date of birth is not possible."),
            UserId = userId,
        };

    /// <summary>Ends the person's access to this record, for example when the wrong person was invited.</summary>
    public void RemoveAccount() => UserId = null;
}
