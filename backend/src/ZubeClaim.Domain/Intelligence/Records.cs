using ZubeClaim.Domain.Claims;

namespace ZubeClaim.Domain.Intelligence;

public enum CheckState
{
    Waiting,
    Running,
    Done,
    Failed,
}

/// <summary>One piece of background work: look at one submitted version of a claim. The database creates it when the claim is submitted.</summary>
public sealed class ClaimCheck
{
    private ClaimCheck() { }

    public Guid Id { get; private set; }
    public Guid ClaimId { get; private set; }
    public Guid InsurerId { get; private set; }
    public int Revision { get; private set; }
    public CheckState State { get; private set; }
    public int Attempts { get; private set; }
    public DateTimeOffset NotBefore { get; private set; }

    /// <summary>Proves which worker holds the work. After a crash the time runs out and another attempt may take it.</summary>
    public Guid? Lease { get; private set; }
    public DateTimeOffset? LeaseUntil { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }
}

/// <summary>Something worth a closer look. Written only by the background worker.</summary>
public sealed class ClaimHint
{
    private ClaimHint() { }

    public Guid Id { get; private set; }
    public Guid ClaimId { get; private set; }
    public Guid InsurerId { get; private set; }
    public int Revision { get; private set; }
    public HintKind Kind { get; private set; }
    public HintStrength Strength { get; private set; }
    public string? Detail { get; private set; }
    public Guid? RelatedClaimId { get; private set; }
    public string RuleVersion { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
}

/// <summary>What a reviewer thought of a hint. It also shows how often the computer is wrong.</summary>
public sealed class HintReview
{
    private HintReview() { }

    public Guid HintId { get; private set; }
    public bool IsUseful { get; private set; }
    public string Note { get; private set; } = null!;
    public Guid By { get; private set; }
    public DateTimeOffset At { get; private set; }

    public static HintReview Create(Guid hintId, bool isUseful, string note, Guid by, DateTimeOffset now) =>
        new() { HintId = hintId, IsUseful = isUseful, Note = PlainNote.Require(note), By = by, At = now };
}

public sealed class DocumentReading
{
    private DocumentReading() { }

    public Guid DocumentId { get; private set; }
    public Guid ClaimId { get; private set; }
    public Guid InsurerId { get; private set; }
    public ReadingStatus Status { get; private set; }
    public int Pages { get; private set; }
    public bool UsedOcr { get; private set; }
    public string ReaderVersion { get; private set; } = null!;
    public DateTimeOffset ReadAt { get; private set; }
}

public sealed class ReadingValue
{
    private ReadingValue() { }

    public Guid Id { get; private set; }
    public Guid DocumentId { get; private set; }
    public int Position { get; private set; }
    public ValueName Name { get; private set; }
    public ValueStatus Status { get; private set; }
    public string? Value { get; private set; }
    public string? Code { get; private set; }
    public int? Quantity { get; private set; }
    public int? Page { get; private set; }
    public string? Quote { get; private set; }
    public double? Confidence { get; private set; }

    public ReadValue AsRead() => new(Name, Status, Value, Page, Quote, Confidence, Code, Quantity);
}

/// <summary>A person's correction. What the computer read stays next to it.</summary>
public sealed class ReadingCorrection
{
    private ReadingCorrection() { }

    public Guid Id { get; private set; }
    public Guid ValueId { get; private set; }
    public string Value { get; private set; } = null!;
    public Guid By { get; private set; }
    public DateTimeOffset At { get; private set; }

    public static ReadingCorrection Create(Guid valueId, string value, Guid by, DateTimeOffset now)
    {
        var text = value.Trim();
        return text.Length is >= 1 and <= 200 && !text.Any(char.IsControl)
            ? new ReadingCorrection { Id = Guid.CreateVersion7(now), ValueId = valueId, Value = text, By = by, At = now }
            : throw new DomainRuleException("The correction must have 1 to 200 ordinary characters.");
    }
}
