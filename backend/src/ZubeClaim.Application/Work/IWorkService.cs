using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Work;

namespace ZubeClaim.Application.Work;

/// <summary>
/// State is the kind's own word, as the clinic may see it. ForMe: I have the duty for the next step, and nobody else is on it.
/// CanOpen: my duty opens the page behind it.
/// </summary>
public sealed record WorkItem(WorkKind Kind, Guid Id, string Person, string Partner, DateOnly CareOn, string State, WorkNext Next, bool ForMe, bool CanOpen, bool CanTake,
    string? TakenBy, bool IsMine, DateTimeOffset At);
public sealed record ColleagueView(Guid Id, string Name);

/// <summary>One list of the clinic's work. Every duty sees where things stand; no reasons, notes, documents or amounts are in it.</summary>
public interface IWorkService
{
    Task<IReadOnlyList<WorkItem>> ListAsync(Actor actor, CancellationToken cancellationToken);
    Task<IReadOnlyList<ColleagueView>> ListColleaguesAsync(Actor actor, WorkKind kind, CancellationToken cancellationToken);

    /// <summary>False means "not found". Somebody who already has it is a conflict.</summary>
    Task<bool> TakeAsync(Actor actor, WorkKind kind, Guid subjectId, CancellationToken cancellationToken);
    Task<bool> GiveBackAsync(Actor actor, WorkKind kind, Guid subjectId, CancellationToken cancellationToken);
    Task<bool> PassAsync(Actor actor, WorkKind kind, Guid subjectId, Guid colleagueId, CancellationToken cancellationToken);
}
