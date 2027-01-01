using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Receipts;

namespace ZubeClaim.Application.Receipts;

public sealed record MoneyAgeView(MoneyAge Age, int Claims, decimal Amount);
public sealed record MoneyPartView(MoneyPart Part, int Claims, decimal Amount, IReadOnlyList<MoneyAgeView> Ages);
public sealed record MoneyDifferenceSum(MoneyDifferenceKind Kind, int Claims, decimal Amount);

/// <summary>NotPaid: how much less than the bill the insurer accepted.</summary>
public sealed record RefusalView(string Insurer, DecisionReason Reason, int Claims, decimal NotPaid);

/// <summary>Only the time in which it was the insurer's turn. Null: nothing was answered yet.</summary>
public sealed record AnswerTimeView(string Insurer, int Answers, double? MedianHours, double? LongestHours, int Waiting);

/// <summary>Sums only. No patient is named here.</summary>
public sealed record MoneyOverview(IReadOnlyList<MoneyPartView> Parts, IReadOnlyList<MoneyDifferenceSum> Differences, IReadOnlyList<RefusalView> Refusals, IReadOnlyList<AnswerTimeView> AnswerTimes);

/// <summary>Part is null if nothing is open and only a difference is left. Open is what the part's sum counts.</summary>
public sealed record MoneyClaimView(Guid ClaimId, Guid InsurerId, string Insurer, string MemberNumber, DateOnly ServiceDate, ClaimState State, MoneyPart? Part, MoneyAge Age, DateOnly SentOn,
    decimal Billed, decimal Agreed, decimal Arrived, decimal Open, MoneyDifference? Difference);

public sealed record ReceivedPartView(Guid ClaimId, string MemberNumber, decimal Amount);
public sealed record TakenBackView(string By, DateTimeOffset At, string Reason);
public sealed record ReceivedView(Guid Id, string Insurer, decimal Amount, DateOnly ArrivedOn, ReceivedWay Way, string? Reference, string NotedBy, DateTimeOffset NotedAt,
    decimal NotMatched, TakenBackView? TakenBack, IReadOnlyList<ReceivedPartView> Parts);

/// <summary>
/// What a clinic is still owed, and what it noted as arrived (ADR-043). For the duty Billing, with two-step sign-in.
/// It reads claims and payments, and writes only the clinic's own notes.
/// </summary>
public interface IClinicMoneyService
{
    public const int MostShown = 500;

    Task<MoneyOverview> OverviewAsync(Actor actor, CancellationToken cancellationToken);

    /// <summary>The oldest first, at most <see cref="MostShown"/>.</summary>
    Task<IReadOnlyList<MoneyClaimView>> ClaimsAsync(Actor actor, CancellationToken cancellationToken);
    Task<IReadOnlyList<ReceivedView>> ReceivedAsync(Actor actor, CancellationToken cancellationToken);

    /// <summary>Refuses what looks like the same money again, unless the person says that it is another payment.</summary>
    Task<Guid> NoteAsync(Actor actor, Guid insurerId, Guid creationKey, ReceivedFacts facts, IReadOnlyList<(Guid ClaimId, decimal Amount)> parts, bool isAnother, CancellationToken cancellationToken);
    Task<bool> TakeBackAsync(Actor actor, Guid paymentId, string reason, CancellationToken cancellationToken);
}
