using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Intelligence;

namespace ZubeClaim.Application.Intelligence;

public sealed record LearnedScore(string ModelVersion, double Score, bool StandsOut, IReadOnlyList<string> MainReasons);

/// <summary>The separate reading service. Null means it cannot be reached now, so the work waits.</summary>
public interface IDocumentReader
{
    Task<Reading?> ReadAsync(byte[] content, CancellationToken cancellationToken);
    Task<LearnedScore?> ScoreAsync(HintFeatures features, CancellationToken cancellationToken);
}

public sealed record HintView(Guid Id, HintKind Kind, HintStrength Strength, string? Detail, Guid? RelatedClaimId, DateTimeOffset At,
    bool? IsUseful, string? Note);
public sealed record ReadingValueView(Guid Id, ValueName Name, ValueStatus Status, string? Value, string? Code, int? Quantity, int? Page,
    string? Quote, double? Confidence, Agreement Agreement, string? Claimed, string? Correction);
public sealed record ReadingView(Guid DocumentId, string FileName, ReadingStatus Status, int Pages, bool UsedOcr, IReadOnlyList<ReadingValueView> Values);

/// <summary>State is null when the claim was submitted before this feature existed.</summary>
public sealed record HintsView(CheckState? State, IReadOnlyList<HintView> Hints, IReadOnlyList<ReadingView> Readings, int DocumentsWaiting);

/// <summary>For the insurer's reviewers and auditors only. Nothing here can change a claim.</summary>
public interface IHintService
{
    Task<HintsView?> GetAsync(Actor actor, Guid claimId, CancellationToken cancellationToken);
    Task<bool> ReviewAsync(Actor actor, Guid claimId, Guid hintId, bool isUseful, string note, CancellationToken cancellationToken);
    Task<bool> CorrectAsync(Actor actor, Guid claimId, Guid valueId, string value, CancellationToken cancellationToken);
    Task<bool> RetryAsync(Actor actor, Guid claimId, CancellationToken cancellationToken);
}
