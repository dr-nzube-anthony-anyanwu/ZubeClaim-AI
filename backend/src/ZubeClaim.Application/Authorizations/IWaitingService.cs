using ZubeClaim.Application.Claims;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;

namespace ZubeClaim.Application.Authorizations;

/// <summary>
/// The insurer's time to answer. DueAt is set while the clock runs, RemainingMinutes while it is paused by a question. Older requests have no
/// clock. Nothing here says that a second reviewer is being asked.
/// </summary>
public sealed record AnswerClock(int Hours, DateTimeOffset? DueAt, int? RemainingMinutes, bool IsOver, int Pauses, bool IsAnswered);
public sealed record TreatmentNoteView(Guid Id, TreatedReason Reason, DateOnly TreatedOn, DateTimeOffset NotedAt, bool IsRevoked);
public sealed record AuthorizationFileView(Guid Id, string FileName, int Size, ScanStatus Scan, bool CanRemove);

/// <summary>For the insurer only: somebody asked to withdraw a large approval.</summary>
public sealed record WithdrawalView(string Reason, DateTimeOffset AskedAt, bool ByMe);
public sealed record AnswerTimeView(int Hours, int LateDays);

/// <summary>What belongs to waiting for an insurer. Null or false means "not found".</summary>
public interface IWaitingService
{
    Task<bool> NoteTreatedAsync(Actor actor, Guid authorizationId, TreatedReason reason, DateOnly treatedOn, CancellationToken cancellationToken);
    Task<bool> RevokeNoteAsync(Actor actor, Guid authorizationId, Guid noteId, CancellationToken cancellationToken);

    Task<AuthorizationFileView?> AddFileAsync(Actor actor, Guid authorizationId, string fileName, byte[] content, CancellationToken cancellationToken);
    Task<ScanStatus?> ScanFileAsync(Actor actor, Guid authorizationId, Guid fileId, CancellationToken cancellationToken);
    Task<bool> RemoveFileAsync(Actor actor, Guid authorizationId, Guid fileId, CancellationToken cancellationToken);
    Task<DocumentContent?> OpenFileAsync(Actor actor, Guid authorizationId, Guid fileId, CancellationToken cancellationToken);

    /// <summary>True when it is withdrawn now, false when a second reviewer must agree first, null for "not found".</summary>
    Task<bool?> WithdrawAsync(Actor actor, Guid authorizationId, int version, string reason, CancellationToken cancellationToken);
    Task<bool> AnswerWithdrawalAsync(Actor actor, Guid authorizationId, int version, bool agreed, CancellationToken cancellationToken);

    Task<AnswerTimeView> GetAnswerTimeAsync(Actor actor, CancellationToken cancellationToken);
    Task SetAnswerTimeAsync(Actor actor, int hours, int lateDays, CancellationToken cancellationToken);
}
