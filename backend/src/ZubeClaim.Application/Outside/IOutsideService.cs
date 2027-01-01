using ZubeClaim.Application.Claims;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Outside;

namespace ZubeClaim.Application.Outside;

public sealed record OutsideInsurerView(Guid Id, string Name);
public sealed record OutsideSummary(Guid Id, string Insurer, string PatientNumber, string Initials, DateOnly ServiceDate, OutsideAnswer Answer, OutsideWay Way,
    decimal Amount, DateOnly? ValidUntil, OutsideState State, OutsideCheck? CheckedHow, bool IsOver, bool HasDocument, bool ICanCheck, DateTimeOffset RecordedAt);
public sealed record OutsideServiceView(string Description, int Quantity, EyeSide Eye);
public sealed record OutsideFileView(Guid Id, string FileName, int Size, ScanStatus Scan, bool CanRemove);

/// <summary>Who names a colleague of the same clinic.</summary>
public sealed record OutsideEventView(OutsideState State, OutsideCheck? How, string? SpokeTo, DateTimeOffset? SpokeAt, string? Reason, string Who, DateTimeOffset At);
public sealed record OutsideView(OutsideSummary Summary, string AnsweredBy, DateTimeOffset AnsweredAt, string? Reference, string RecordedBy, string? Reason, int Version,
    bool CanTakeFiles, IReadOnlyList<OutsideServiceView> Services, IReadOnlyList<OutsideFileView> Files, IReadOnlyList<OutsideEventView> History,
    DateTimeOffset? AskedAt, OutsideRefusal? Refusal);
public sealed record NewOutsideService(string Description, int Quantity, EyeSide Eye);

/// <summary>
/// Answers of insurers that do not use ZubeClaim, as a clinic wrote them down. Only that clinic sees them. Null or false means "not found".
/// </summary>
public interface IOutsideService
{
    Task<IReadOnlyList<OutsideInsurerView>> ListInsurersAsync(Actor actor, CancellationToken cancellationToken);
    Task<Guid> AddInsurerAsync(Actor actor, string name, CancellationToken cancellationToken);
    Task<bool> CloseInsurerAsync(Actor actor, Guid insurerId, CancellationToken cancellationToken);

    Task<IReadOnlyList<OutsideSummary>> ListAsync(Actor actor, CancellationToken cancellationToken);
    Task<OutsideView?> GetAsync(Actor actor, Guid recordId, CancellationToken cancellationToken);

    /// <summary>The same key gives the same record, so pressing twice records once.</summary>
    Task<Guid?> RecordAsync(Actor actor, Guid insurerId, Guid creationKey, OutsideFacts facts, IReadOnlyList<NewOutsideService> services, CancellationToken cancellationToken);
    Task<bool> CheckAsync(Actor actor, Guid recordId, int version, OutsideCheck how, string? spokeTo, DateTimeOffset? spokeAt, CancellationToken cancellationToken);
    Task<bool> DoubtAsync(Actor actor, Guid recordId, int version, string reason, CancellationToken cancellationToken);
    Task<bool> EndAsync(Actor actor, Guid recordId, int version, string reason, CancellationToken cancellationToken);

    Task<OutsideFileView?> AddFileAsync(Actor actor, Guid recordId, string fileName, byte[] content, CancellationToken cancellationToken);
    Task<ScanStatus?> ScanFileAsync(Actor actor, Guid recordId, Guid fileId, CancellationToken cancellationToken);
    Task<bool> RemoveFileAsync(Actor actor, Guid recordId, Guid fileId, CancellationToken cancellationToken);
    Task<DocumentContent?> OpenFileAsync(Actor actor, Guid recordId, Guid fileId, CancellationToken cancellationToken);
}
