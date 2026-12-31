using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Domain.Organizations;

public enum GuardianRelation
{
    Parent,
    LegalGuardian,
}

/// <summary>What the insurer looked at before it made the link. A fixed list, so nobody types private details here.</summary>
public enum GuardianProof
{
    BirthCertificate,
    CourtPaper,
    FamilyPlanRecords,
}

/// <summary>
/// Lets a parent or guardian see the cover and claims of one child. Only the insurer makes it, after checking a proof.
/// It belongs to the person who had the account on that day, and it stops by itself on the child's 18th birthday (ADR-038).
/// </summary>
public sealed class GuardianLink
{
    public const int AdultAge = 18;

    private GuardianLink() { }

    public Guid Id { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid ChildId { get; private set; }
    public Guid GuardianId { get; private set; }

    /// <summary>The verified person. If the insurance record later gets another account, that account has no access.</summary>
    public Guid GuardianUserId { get; private set; }
    public GuardianRelation Relation { get; private set; }
    public GuardianProof Proof { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid? EndedBy { get; private set; }
    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>The 18th birthday. Somebody born on 29 February turns 18 on 28 February.</summary>
    public static DateOnly AdultFrom(DateOnly born) => born.AddYears(AdultAge);

    public static GuardianLink Create(InsuredMember child, InsuredMember guardian, GuardianRelation relation, GuardianProof proof, Guid createdBy, DateTimeOffset now)
    {
        var today = BusinessCalendar.Today(now);
        if (child.InsurerId != guardian.InsurerId || child.Id == guardian.Id)
        {
            throw new DomainRuleException("Choose two different members of your own.");
        }

        if (AdultFrom(child.DateOfBirth) <= today)
        {
            throw new DomainRuleException("This member is 18 or older. Adults see their own cover, and nobody sees it for them.");
        }

        if (AdultFrom(guardian.DateOfBirth) > today)
        {
            throw new DomainRuleException("A parent or guardian must be 18 or older.");
        }

        if (guardian.UserId is not { } person)
        {
            throw new DomainRuleException("The parent or guardian needs an account first. Invite them under \"Members who can sign in\".");
        }

        if (person == createdBy || child.UserId == createdBy)
        {
            throw new DomainRuleException("This is about you. Another administrator must check and make this link.");
        }

        if (relation is GuardianRelation.LegalGuardian && proof is GuardianProof.BirthCertificate)
        {
            throw new DomainRuleException("A birth certificate shows the parents, not a legal guardian. Look at a court paper or the family plan records.");
        }

        return new GuardianLink
        {
            Id = Guid.CreateVersion7(now),
            InsurerId = child.InsurerId,
            ChildId = child.Id,
            GuardianId = guardian.Id,
            GuardianUserId = person,
            Relation = relation,
            Proof = proof,
            CreatedBy = createdBy,
            CreatedAt = now,
        };
    }

    public void End(Guid endedBy, DateTimeOffset now)
    {
        if (EndedAt is not null)
        {
            return;
        }

        EndedAt = now;
        EndedBy = endedBy;
    }
}
