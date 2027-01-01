using System.Text.RegularExpressions;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Domain.Outside;

/// <summary>An insurer that does not use ZubeClaim. Only a name in one clinic's own list, never an organization here.</summary>
public sealed class OutsideInsurer
{
    /// <summary>The owner's rule while only made-up data is allowed: no real insurer can appear by accident (ADR-039).</summary>
    public const string Prefix = "ZC-Fictional ";

    private OutsideInsurer() { }

    public Guid Id { get; private set; }
    public Guid ProviderId { get; private set; }
    public string Name { get; private set; } = null!;
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }

    public static OutsideInsurer Create(Guid providerId, string name, Guid createdBy, DateTimeOffset now)
    {
        var clean = OutsideText.Require(name, "name", 100);
        return new OutsideInsurer
        {
            Id = Guid.CreateVersion7(now),
            ProviderId = providerId,
            Name = clean.StartsWith(Prefix, StringComparison.Ordinal) && clean.Length > Prefix.Length
                ? clean
                : throw new DomainRuleException($"Use a made-up name that starts with \"{Prefix.Trim()}\". Real insurers are not allowed yet."),
            CreatedBy = createdBy,
            CreatedAt = now,
        };
    }

    public void Close(DateTimeOffset now) => ClosedAt ??= now;
}

/// <summary>What the insurer said, as the clinic wrote it down. ZubeClaim never calls it approved.</summary>
public enum OutsideAnswer
{
    Yes,
    Partly,
    No,
}

public enum OutsideWay
{
    Telephone,
    Email,
    Letter,
    Portal,
}

public enum OutsideState
{
    /// <summary>One person wrote it down. Nobody has checked it.</summary>
    Recorded,

    /// <summary>A colleague compared it with the insurer's document, its portal, or a second call.</summary>
    Checked,

    /// <summary>Something does not fit.</summary>
    Doubted,

    /// <summary>No longer valid, or written down by mistake.</summary>
    Ended,
}

public enum OutsideCheck
{
    ComparedDocument,
    LookedInPortal,
    CalledBack,
}

/// <summary>What the clinic writes down. There is no field for a full name, a birth date or a national number.</summary>
public sealed record OutsideFacts(string PatientNumber, string Initials, DateOnly ServiceDate, OutsideAnswer Answer, OutsideWay Way, string AnsweredBy,
    DateTimeOffset AnsweredAt, string? Reference, decimal Amount, DateOnly? ValidUntil,
    DateTimeOffset? AskedAt = null, OutsideRefusal? Refusal = null);

/// <summary>
/// An answer of an insurer outside ZubeClaim, as one clinic recorded it. It is the clinic's own statement. It never becomes a decision,
/// a payment or an authorization here, and its facts never change: a mistake is ended and written down again (ADR-039).
/// </summary>
public sealed partial class OutsideRecord
{
    public const int MostDaysBack = 90;
    public const int MostFiles = 5;

    private OutsideRecord() { }

    public Guid Id { get; private set; }
    public Guid ProviderId { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid CreationKey { get; private set; }

    /// <summary>The clinic's own file number, not a member number and not a national number.</summary>
    public string PatientNumber { get; private set; } = null!;
    public string Initials { get; private set; } = null!;
    public DateOnly ServiceDate { get; private set; }
    public OutsideAnswer Answer { get; private set; }
    public OutsideWay Way { get; private set; }
    public string AnsweredBy { get; private set; } = null!;
    public DateTimeOffset AnsweredAt { get; private set; }
    public string? Reference { get; private set; }
    public decimal Amount { get; private set; }
    public DateOnly? ValidUntil { get; private set; }
    public int Services { get; private set; }

    /// <summary>Optional: when the clinic asked, and why the insurer did not say yes to everything. Records from before S6b have neither.</summary>
    public DateTimeOffset? AskedAt { get; private set; }
    public OutsideRefusal? Refusal { get; private set; }

    public OutsideState State { get; private set; }
    public int Version { get; private set; }
    public Guid RecordedBy { get; private set; }
    public DateTimeOffset RecordedAt { get; private set; }
    public OutsideCheck? CheckedHow { get; private set; }
    public Guid? CheckedBy { get; private set; }

    /// <summary>For a call back: who answered at the insurer, and when.</summary>
    public string? SpokeTo { get; private set; }
    public DateTimeOffset? SpokeAt { get; private set; }

    /// <summary>Why it is doubted or ended.</summary>
    public string? Reason { get; private set; }

    public static OutsideRecord Create(OutsideInsurer insurer, Guid creationKey, OutsideFacts facts, int services, Guid recordedBy, DateTimeOffset now)
    {
        var today = BusinessCalendar.Today(now);
        if (insurer.ClosedAt is not null)
        {
            throw new DomainRuleException("This insurer is no longer in your list.");
        }

        if (services is < 1 or > OutsideService.Most)
        {
            throw new DomainRuleException($"Name 1 to {OutsideService.Most} services.");
        }

        if (facts.ServiceDate < today.AddDays(-MostDaysBack) || facts.ServiceDate > today.AddYears(1))
        {
            throw new DomainRuleException($"The day of care can be up to {MostDaysBack} days ago, or up to a year ahead.");
        }

        // A few minutes of patience, because a computer's clock is not always right.
        if (facts.AnsweredAt > now.AddMinutes(5) || facts.AnsweredAt < now.AddDays(-MostDaysBack))
        {
            throw new DomainRuleException($"The answer must be from the last {MostDaysBack} days, not from the future.");
        }

        if (facts.Answer is OutsideAnswer.No ? facts.Amount != 0 || facts.ValidUntil is not null : facts.Amount <= 0 || facts.ValidUntil is null)
        {
            throw new DomainRuleException(facts.Answer is OutsideAnswer.No
                ? "If the insurer said no, leave out the amount and the last day."
                : "Write down the amount and the last day the insurer named.");
        }

        if (facts.ValidUntil < BusinessCalendar.Today(facts.AnsweredAt) || facts.ValidUntil > today.AddYears(2))
        {
            throw new DomainRuleException("The last day must be after the answer, and within two years.");
        }

        if (facts.AskedAt > facts.AnsweredAt || facts.AskedAt < facts.AnsweredAt.AddYears(-1))
        {
            throw new DomainRuleException("You must have asked before the answer, and at most a year before it.");
        }

        if (facts.Refusal is not null && facts.Answer is OutsideAnswer.Yes)
        {
            throw new DomainRuleException("If the insurer said yes to everything, leave out the reason.");
        }

        return new OutsideRecord
        {
            Id = Guid.CreateVersion7(now),
            ProviderId = insurer.ProviderId,
            InsurerId = insurer.Id,
            CreationKey = creationKey,
            PatientNumber = PatientPattern().IsMatch(facts.PatientNumber.Trim()) && !OutsideText.LooksLikeNationalNumber(facts.PatientNumber)
                ? facts.PatientNumber.Trim()
                : throw new DomainRuleException("Use your own file number, such as F-1024: letters, digits, - and /, with a digit. Never a national or phone number."),
            Initials = InitialsOf(facts.Initials),
            ServiceDate = facts.ServiceDate,
            Answer = facts.Answer,
            Way = facts.Way,
            AnsweredBy = OutsideText.Require(facts.AnsweredBy, "person who answered", 100),
            AnsweredAt = facts.AnsweredAt,
            Reference = string.IsNullOrWhiteSpace(facts.Reference) ? null : OutsideText.Require(facts.Reference, "insurer's number", 40),
            Amount = Naira.Require(facts.Amount, "amount"),
            ValidUntil = facts.ValidUntil,
            Services = services,
            AskedAt = facts.AskedAt,
            Refusal = facts.Refusal,
            State = OutsideState.Recorded,
            Version = 1,
            RecordedBy = recordedBy,
            RecordedAt = now,
        };
    }

    public bool CanTakeFiles => State is OutsideState.Recorded or OutsideState.Doubted;

    public void RequireVersion(int seen)
    {
        if (seen != Version)
        {
            throw new ClaimConflictException("Someone changed this record. Reload it and try again.");
        }
    }

    /// <summary>A file came or went, so somebody who is checking must look again.</summary>
    public void FilesChanged()
    {
        if (!CanTakeFiles)
        {
            throw new ClaimConflictException("Files can only be added before somebody has checked the record.");
        }

        Version++;
    }

    public void Check(OutsideCheck how, string? spokeTo, DateTimeOffset? spokeAt, bool hasSafeFile, bool addedAFile, Guid by, DateTimeOffset now)
    {
        if (State is not (OutsideState.Recorded or OutsideState.Doubted))
        {
            throw new ClaimConflictException("This record was already checked or ended.");
        }

        if (by == RecordedBy || addedAFile)
        {
            throw new DomainRuleException("You wrote this down or added its document. A colleague must check it.");
        }

        if (how is OutsideCheck.ComparedDocument && !hasSafeFile)
        {
            throw new DomainRuleException("There is no safe document to compare with. Call the insurer back, or look in its portal.");
        }

        if (how is OutsideCheck.CalledBack ? string.IsNullOrWhiteSpace(spokeTo) || spokeAt is null : !string.IsNullOrWhiteSpace(spokeTo) || spokeAt is not null)
        {
            throw new DomainRuleException("Say who answered your call and when. For the other ways, leave this out.");
        }

        if (spokeAt > now.AddMinutes(5) || spokeAt < AnsweredAt)
        {
            throw new DomainRuleException("Your call must be after the first answer, and not in the future.");
        }

        Move(OutsideState.Checked);
        (CheckedHow, CheckedBy, SpokeAt) = (how, by, spokeAt);
        SpokeTo = how is OutsideCheck.CalledBack ? OutsideText.Require(spokeTo!, "person who answered", 100) : null;
        Reason = null;
    }

    public void Doubt(string reason)
    {
        if (State is not (OutsideState.Recorded or OutsideState.Checked))
        {
            throw new ClaimConflictException("This record is already doubted or ended.");
        }

        Move(OutsideState.Doubted);
        Reason = OutsideText.Require(reason, "reason", 500);
    }

    public void End(string reason)
    {
        if (State is OutsideState.Ended)
        {
            throw new ClaimConflictException("This record has ended.");
        }

        Move(OutsideState.Ended);
        Reason = OutsideText.Require(reason, "reason", 500);
    }

    private void Move(OutsideState next)
    {
        State = next;
        Version++;
        (CheckedHow, CheckedBy, SpokeTo, SpokeAt) = (null, null, null, null);
    }

    private static string InitialsOf(string text)
    {
        var letters = text.Replace(".", "", StringComparison.Ordinal).Replace(" ", "", StringComparison.Ordinal).ToUpperInvariant();
        return letters.Length is >= 1 and <= 4 && letters.All(char.IsAsciiLetterUpper)
            ? letters
            : throw new DomainRuleException("Use 1 to 4 initials, such as A.O., not the full name.");
    }

    [GeneratedRegex("^(?=.*[0-9])[A-Za-z0-9/-]{1,30}$")]
    private static partial Regex PatientPattern();
}

/// <summary>A service the insurer talked about. The amount belongs to the whole answer.</summary>
public sealed class OutsideService
{
    public const int Most = 20;

    private OutsideService() { }

    public Guid Id { get; private set; }
    public Guid RecordId { get; private set; }
    public int Position { get; private set; }
    public string Description { get; private set; } = null!;
    public int Quantity { get; private set; }
    public EyeSide Eye { get; private set; }

    public static OutsideService Create(Guid recordId, int position, string description, int quantity, EyeSide eye, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        RecordId = recordId,
        Position = position,
        Description = OutsideText.Require(description, "service", 200),
        Quantity = quantity is >= 1 and <= 1000 ? quantity : throw new DomainRuleException("The quantity must be between 1 and 1,000."),
        Eye = eye,
    };
}

/// <summary>Proof for a record. It is protected like a document of a claim.</summary>
public sealed class OutsideFile
{
    private OutsideFile() { }

    public Guid Id { get; private set; }
    public Guid RecordId { get; private set; }
    public string FileName { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public int Size { get; private set; }
    public byte[] Sha256 { get; private set; } = null!;
    public ScanStatus Scan { get; private set; }
    public DateTimeOffset? ScannedAt { get; private set; }
    public Guid UploadedBy { get; private set; }
    public DateTimeOffset UploadedAt { get; private set; }

    public static OutsideFile Create(Guid recordId, string suggestedName, FileKind kind, int size, byte[] sha256, Guid uploadedBy, DateTimeOffset now)
    {
        var name = FileKinds.SafeName(suggestedName, kind);
        return new OutsideFile
        {
            Id = Guid.CreateVersion7(now),
            RecordId = recordId,
            // People often name a scan after the patient's number. Such a name is not kept.
            FileName = OutsideText.LooksLikeNationalNumber(name) ? "document" + kind.Extension : name,
            ContentType = kind.ContentType,
            Size = size,
            Sha256 = sha256,
            Scan = ScanStatus.Waiting,
            UploadedBy = uploadedBy,
            UploadedAt = now,
        };
    }

    public void Record(ScanStatus result, DateTimeOffset now)
    {
        if (Scan is not ScanStatus.Waiting)
        {
            throw new ClaimConflictException("This file was already scanned.");
        }

        (Scan, ScannedAt) = (result, result is ScanStatus.Waiting ? null : now);
    }
}

/// <summary>History. The database writes it itself with every change of a record.</summary>
public sealed class OutsideEvent
{
    private OutsideEvent() { }

    public Guid Id { get; private set; }
    public Guid RecordId { get; private set; }
    public int RecordVersion { get; private set; }
    public OutsideState State { get; private set; }
    public OutsideCheck? How { get; private set; }
    public string? SpokeTo { get; private set; }
    public DateTimeOffset? SpokeAt { get; private set; }
    public string? Reason { get; private set; }
    public Guid ActorId { get; private set; }
    public DateTimeOffset At { get; private set; }
}

/// <summary>Text about outside insurers. It refuses what looks like a national number, and what looks like our own authorization.</summary>
public static partial class OutsideText
{
    public static string Require(string text, string what, int most)
    {
        var clean = PlainText.Require(text, what, most);
        if (LooksLikeNationalNumber(clean))
        {
            throw new DomainRuleException("This looks like a national or phone number with 11 digits. Leave it out.");
        }

        return LooksLikeOurs(clean)
            ? throw new DomainRuleException("Codes that start with DEMO-AUTH come only from insurers on ZubeClaim. Write down the insurer's own number.")
            : clean;
    }

    /// <summary>Exactly 11 digits, also with single spaces or dashes between them. A NIN and a phone number look like this.</summary>
    public static bool LooksLikeNationalNumber(string text) => ElevenDigits().IsMatch(text);

    private static bool LooksLikeOurs(string text) =>
        string.Concat(text.Where(char.IsLetterOrDigit)).Contains("demoauth", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex("(?<![0-9])(?<![0-9][ -])[0-9]([ -]?[0-9]){10}(?![ -]?[0-9])")]
    private static partial Regex ElevenDigits();
}
