using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Domain.Authorizations;

/// <summary>What an insurer promises: hours to answer, and how many days after treatment a clinic may still ask.</summary>
public static class AnswerTime
{
    public const int DefaultHours = 1;
    public const int MostHours = 24;
    public const int DefaultLateDays = 14;

    public static int RequireHours(int hours) => hours is >= 1 and <= MostHours
        ? hours
        : throw new DomainRuleException($"The time to answer can be 1 to {MostHours} hours.");

    public static int RequireLateDays(int days) => days is >= 2 and <= 30
        ? days
        : throw new DomainRuleException("A late request can be possible for 2 to 30 days after treatment.");
}

public enum TreatedReason
{
    /// <summary>Care could not wait. Possible at any time.</summary>
    Urgent,

    /// <summary>The insurer's time was over.</summary>
    NoAnswer,
}

/// <summary>
/// The clinic's own statement that it treated the patient before the insurer answered. It is not an approval, changes no amount, and is
/// never deleted: a mistake is marked as one (ADR-042).
/// </summary>
public sealed class TreatmentNote
{
    private TreatmentNote() { }

    public Guid Id { get; private set; }
    public Guid AuthorizationId { get; private set; }
    public TreatedReason Reason { get; private set; }
    public DateOnly TreatedOn { get; private set; }
    public Guid NotedBy { get; private set; }
    public DateTimeOffset NotedAt { get; private set; }
    public Guid? RevokedBy { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public static TreatmentNote Create(TreatmentAuthorization request, TreatedReason reason, DateOnly treatedOn, bool timeIsOver, Guid notedBy, DateTimeOffset now)
    {
        if (!request.IsWaiting)
        {
            throw new ClaimConflictException("The insurer has answered, or the request has ended. A note is only for treatment before the answer.");
        }

        if (request.LateReason is not null)
        {
            throw new DomainRuleException("This request was made after treatment, so the insurer already knows.");
        }

        if (reason is TreatedReason.NoAnswer && !timeIsOver)
        {
            throw new DomainRuleException("The insurer still has time to answer. Urgent care never waits: then choose that reason.");
        }

        return treatedOn < BusinessCalendar.Today(request.CreatedAt) || treatedOn > BusinessCalendar.Today(now)
            ? throw new DomainRuleException("The day of treatment must be between the day of the request and today.")
            : new TreatmentNote
            {
                Id = Guid.CreateVersion7(now),
                AuthorizationId = request.Id,
                Reason = reason,
                TreatedOn = treatedOn,
                NotedBy = notedBy,
                NotedAt = now,
            };
    }

    public void Revoke(Guid by, DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            throw new ClaimConflictException("This note was already marked as a mistake.");
        }

        (RevokedBy, RevokedAt) = (by, now);
    }
}

/// <summary>An insurer takes an unused approval back before the day of care. What two people approved, two people must withdraw.</summary>
public sealed class AuthorizationWithdrawal
{
    private AuthorizationWithdrawal() { }

    public Guid Id { get; private set; }
    public Guid AuthorizationId { get; private set; }
    public string Reason { get; private set; } = null!;
    public bool NeedsSecondPerson { get; private set; }
    public Guid AskedBy { get; private set; }
    public DateTimeOffset AskedAt { get; private set; }
    public bool? Agreed { get; private set; }
    public Guid? AnsweredBy { get; private set; }
    public DateTimeOffset? AnsweredAt { get; private set; }

    public bool IsOpen => NeedsSecondPerson && Agreed is null;

    public static AuthorizationWithdrawal Create(TreatmentAuthorization request, string reason, bool needsSecondPerson, Guid askedBy, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        AuthorizationId = request.Id,
        Reason = PlainNote.Require(reason),
        NeedsSecondPerson = needsSecondPerson,
        AskedBy = askedBy,
        AskedAt = now,
    };

    /// <summary>In words, why it is not possible now. Null means that it is.</summary>
    public static string? Problem(TreatmentAuthorization request, bool isUsed, bool isTreated, DateOnly today) =>
        !request.IsApproved ? "Only an approval can be withdrawn."
        : isUsed ? "A claim uses this approval, so it can no longer be withdrawn."
        : isTreated ? "The clinic noted that the patient was treated, so the approval can no longer be withdrawn."
        : today >= request.TreatmentDate ? "The day of care has come, so the approval can no longer be withdrawn."
        : null;

    public void Answer(bool agreed, Guid by, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            throw new ClaimConflictException("Nobody is asked to agree right now.");
        }

        if (by == AskedBy)
        {
            throw new DomainRuleException("Another reviewer must agree.");
        }

        (Agreed, AnsweredBy, AnsweredAt) = (agreed, by, now);
    }
}

/// <summary>A test result or letter for a request. It is protected like a document of a claim.</summary>
public sealed class AuthorizationFile
{
    public const int Most = 5;

    private AuthorizationFile() { }

    public Guid Id { get; private set; }
    public Guid AuthorizationId { get; private set; }
    public string FileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public int Size { get; private set; }
    public byte[] Sha256 { get; private set; } = null!;
    public ScanStatus Scan { get; private set; }
    public DateTimeOffset? ScannedAt { get; private set; }
    public Guid UploadedBy { get; private set; }
    public DateTimeOffset UploadedAt { get; private set; }

    public static AuthorizationFile Create(Guid authorizationId, string suggestedName, FileKind kind, int size, byte[] sha256, Guid uploadedBy, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        AuthorizationId = authorizationId,
        FileName = FileKinds.SafeName(suggestedName, kind),
        ContentType = kind.ContentType,
        Size = size,
        Sha256 = sha256,
        Scan = ScanStatus.Waiting,
        UploadedBy = uploadedBy,
        UploadedAt = now,
    };

    public void Record(ScanStatus result, DateTimeOffset now)
    {
        if (Scan is not ScanStatus.Waiting)
        {
            throw new ClaimConflictException("This file was already scanned.");
        }

        (Scan, ScannedAt) = (result, result is ScanStatus.Waiting ? null : now);
    }
}
