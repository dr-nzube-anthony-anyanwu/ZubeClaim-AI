namespace ZubeClaim.Infrastructure.Assistants;

/// <summary>One request for a summary. The work itself happens in the background.</summary>
public sealed class SummaryJob
{
    private SummaryJob() { }

    public Guid Id { get; private set; }
    public Guid ClaimId { get; private set; }
    public Guid InsurerId { get; private set; }
    public int Revision { get; private set; }
    public Guid RequestedBy { get; private set; }
    public string State { get; private set; } = null!;
    public int Attempts { get; private set; }
    public DateTimeOffset NotBefore { get; private set; }
    public Guid? Lease { get; private set; }
    public DateTimeOffset? LeaseUntil { get; private set; }

    /// <summary>Where the workflow stopped, so a crash never pays for the same call twice.</summary>
    public string? CheckpointId { get; private set; }
    public string? Checkpoint { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }

    /// <summary>NotBefore matters only after a failed attempt. A new job is ready at once, whatever a jumping clock says.</summary>
    public static SummaryJob Create(Guid claimId, Guid insurerId, int revision, Guid by, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now), ClaimId = claimId, InsurerId = insurerId, Revision = revision, RequestedBy = by, State = "Waiting", NotBefore = DateTimeOffset.UnixEpoch, CreatedAt = now,
    };
}

public sealed class ClaimSummary
{
    private ClaimSummary() { }

    public Guid JobId { get; private set; }
    public Guid ClaimId { get; private set; }
    public Guid InsurerId { get; private set; }
    public int Revision { get; private set; }
    public string PromptVersion { get; private set; } = null!;
    public string? Route { get; private set; }
    public string? Model { get; private set; }
    public string? Provider { get; private set; }

    /// <summary>Why no language model wrote it: Off, Limit, Failed, or what the check found.</summary>
    public string? WhyBuiltIn { get; private set; }
    public string Facts { get; private set; } = null!;
    public string Sentences { get; private set; } = null!;
    public decimal CostUsd { get; private set; }
    public int Milliseconds { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
}

/// <summary>The cost book: every call to a language model, without a word of its content.</summary>
public sealed class ModelCall
{
    private ModelCall() { }

    public Guid Id { get; private set; }
    public DateTimeOffset At { get; private set; }
    public Guid? InsurerId { get; private set; }
    public string Route { get; private set; } = null!;
    public string Model { get; private set; } = null!;
    public string? Provider { get; private set; }
    public string Outcome { get; private set; } = null!;
    public int? InputTokens { get; private set; }
    public int? OutputTokens { get; private set; }
    public decimal ReservedUsd { get; private set; }
    public decimal? CostUsd { get; private set; }
    public int? Milliseconds { get; private set; }
}
