using ZubeClaim.Domain.Authorizations;

namespace ZubeClaim.Domain.Claims;

/// <summary>
/// One request for payment. The content lives in numbered revisions; this record holds only where the claim is
/// and who is responsible. Version increases with every change, so nobody overwrites a change they have not seen.
/// </summary>
public sealed class Claim
{
    private Claim() { }

    public Guid Id { get; private set; }
    public Guid ProviderId { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid MemberId { get; private set; }
    public Guid EnrollmentId { get; private set; }
    public Guid EligibilityCheckId { get; private set; }

    /// <summary>Chosen by the browser, so sending the same request twice creates one claim.</summary>
    public Guid CreationKey { get; private set; }
    public DateOnly ServiceDate { get; private set; }
    public ClaimState State { get; private set; }
    public int CurrentRevision { get; private set; }
    public Guid? AssignedTo { get; private set; }
    public int Version { get; private set; }
    /// <summary>When the clinic agreed to a partly approved amount. After that it cannot appeal; the member still can.</summary>
    public DateTimeOffset? AcceptedAt { get; private set; }
    /// <summary>The visit it was filled from, if there was one. The claim stands alone afterwards.</summary>
    public Guid? VisitId { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public bool ContentIsOpen => State is ClaimState.Draft or ClaimState.NeedsInformation;

    public static Claim Create(Guid providerId, Guid insurerId, Guid memberId, Guid enrollmentId, Guid checkId,
        Guid creationKey, DateOnly serviceDate, Guid createdBy, DateTimeOffset now, Guid? visitId = null) => new()
        {
            Id = Guid.CreateVersion7(now),
            ProviderId = providerId,
            InsurerId = insurerId,
            MemberId = memberId,
            EnrollmentId = enrollmentId,
            EligibilityCheckId = checkId,
            CreationKey = creationKey,
            ServiceDate = serviceDate,
            State = ClaimState.Draft,
            CurrentRevision = 1,
            Version = 1,
            VisitId = visitId,
            CreatedBy = createdBy,
            CreatedAt = now,
        };

    public void RequireVersion(int seen)
    {
        if (seen != Version)
        {
            throw new ClaimConflictException("Someone changed this claim. Reload it and try again.");
        }
    }

    public void RequireOpenContent()
    {
        if (!ContentIsOpen)
        {
            throw new ClaimConflictException("A submitted claim cannot be changed.");
        }
    }

    public void Touch() => Version++;

    /// <summary>Links what the insurer agreed to before treatment. A claim may have several; each belongs to one claim only.</summary>
    public ClaimAuthorization Use(TreatmentAuthorization authorization, DateTimeOffset now)
    {
        RequireOpenContent();
        if (!authorization.Fits(this))
        {
            throw new DomainRuleException("This authorization does not fit: it must be approved, for the same patient and plan, and valid on the day of treatment.");
        }

        Version++;
        return ClaimAuthorization.Link(Id, authorization.Id, now);
    }

    public void StopUsing(ClaimAuthorization link, DateTimeOffset now)
    {
        RequireOpenContent();
        link.End(now);
        Version++;
    }

    /// <summary>Moves the claim and returns the previous state for the history.</summary>
    public ClaimState MoveTo(ClaimState next, ClaimParty by)
    {
        if (!ClaimSteps.IsAllowed(State, next, by))
        {
            throw new ClaimConflictException("This step is not possible for the claim right now.");
        }

        if (next is ClaimState.AppealPending && AcceptedAt is not null)
        {
            throw new ClaimConflictException("You accepted this decision, so it cannot be appealed.");
        }

        var previous = State;
        State = next;
        if (next is ClaimState.Resubmitted or ClaimState.AppealPending || (previous, next) is (ClaimState.AwaitingSecondApproval, ClaimState.UnderReview))
        {
            AssignedTo = null;
        }

        Version++;
        return previous;
    }

    public void Accept(DateTimeOffset now)
    {
        if (State is not ClaimState.PartiallyApproved || AcceptedAt is not null)
        {
            throw new ClaimConflictException("Only a partly approved claim can be accepted, once.");
        }

        AcceptedAt = now;
        Version++;
    }

    public void AskForInformation()
    {
        MoveTo(ClaimState.NeedsInformation, ClaimParty.Reviewer);
        CurrentRevision++;
    }

    public void AssignTo(Guid reviewer)
    {
        if (AssignedTo is { } other && other != reviewer)
        {
            throw new ClaimConflictException("Another reviewer is already working on this claim.");
        }

        AssignedTo = reviewer;
    }

    public void Release()
    {
        if (State is not ClaimState.UnderReview || AssignedTo is null)
        {
            throw new ClaimConflictException("Nobody is reviewing this claim right now.");
        }

        AssignedTo = null;
        Version++;
    }

    public void RequireReviewer(Guid reviewer)
    {
        if (State is not ClaimState.UnderReview || AssignedTo != reviewer)
        {
            throw new ClaimConflictException("Take this claim before working on it.");
        }
    }
}

/// <summary>One authorization of a claim. An ended link stays as history; the authorization is then free for another claim.</summary>
public sealed class ClaimAuthorization
{
    private ClaimAuthorization() { }

    public Guid Id { get; private set; }
    public Guid ClaimId { get; private set; }
    public Guid AuthorizationId { get; private set; }
    public DateTimeOffset LinkedAt { get; private set; }
    public DateTimeOffset? EndedAt { get; private set; }

    internal static ClaimAuthorization Link(Guid claimId, Guid authorizationId, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        ClaimId = claimId,
        AuthorizationId = authorizationId,
        LinkedAt = now,
    };

    internal void End(DateTimeOffset now) => EndedAt ??= now;
}
