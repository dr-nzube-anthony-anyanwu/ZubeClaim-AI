using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Outside;
using ZubeClaim.Domain.Receipts;

namespace ZubeClaim.Application.Receipts;

public sealed record OutsideAgeView(MoneyAge Age, int Bills, decimal Amount);
public sealed record OutsideDifferenceSum(MoneyDifferenceKind Kind, int Bills, decimal Amount);

/// <summary>Reason is null if nobody wrote one down.</summary>
public sealed record OutsideRefusalView(string Insurer, OutsideRefusal? Reason, int Answers);

/// <summary>WithoutDay: answers in which nobody wrote down when the clinic had asked. They are not in the times.</summary>
public sealed record OutsideTimeView(string Insurer, int Answers, double? MedianHours, double? LongestHours, int WithoutDay);

/// <summary>Sums only, and only about insurers outside ZubeClaim. They are never added to the sums about claims here.</summary>
public sealed record OutsideMoneyOverview(int Bills, decimal Amount, IReadOnlyList<OutsideAgeView> Ages, int NotBilled, IReadOnlyList<OutsideDifferenceSum> Differences,
    IReadOnlyList<OutsideRefusalView> Refusals, IReadOnlyList<OutsideTimeView> AnswerTimes);

public sealed record OutsideBilled(Guid BillId, decimal Amount, DateOnly SentOn, MoneyAge Age, decimal Expected, decimal Arrived, decimal Open, MoneyDifference? Difference);

/// <summary>An outside answer that can be billed, or was. Named is the amount the insurer named. Bill is null if none is noted.</summary>
public sealed record OutsideMoneyView(Guid RecordId, Guid InsurerId, string Insurer, string PatientNumber, DateOnly ServiceDate, OutsideState State, decimal Named, OutsideBilled? Bill);

public sealed record OutsideBillView(Guid Id, string Insurer, string PatientNumber, decimal Amount, DateOnly SentOn, string NotedBy, DateTimeOffset NotedAt, TakenBackView? TakenBack);
public sealed record OutsidePartView(Guid BillId, string PatientNumber, decimal Amount);
public sealed record OutsidePaymentView(Guid Id, string Insurer, decimal Amount, DateOnly ArrivedOn, ReceivedWay Way, string? Reference, string NotedBy, DateTimeOffset NotedAt,
    decimal NotMatched, TakenBackView? TakenBack, IReadOnlyList<OutsidePartView> Parts);

/// <summary>
/// Bills to insurers outside ZubeClaim, and what the clinic noted as arrived for them (ADR-043). For the duty Billing, with two-step
/// sign-in. Nobody outside is contacted, and nothing here touches a claim. Null or false means "not found".
/// </summary>
public interface IOutsideMoneyService
{
    public const int MostShown = 500;

    Task<OutsideMoneyOverview> OverviewAsync(Actor actor, CancellationToken cancellationToken);

    /// <summary>The oldest day of care first, at most <see cref="MostShown"/>.</summary>
    Task<IReadOnlyList<OutsideMoneyView>> ListAsync(Actor actor, CancellationToken cancellationToken);
    Task<IReadOnlyList<OutsideBillView>> BillsAsync(Actor actor, CancellationToken cancellationToken);
    Task<Guid?> NoteBillAsync(Actor actor, Guid recordId, Guid creationKey, decimal amount, DateOnly sentOn, CancellationToken cancellationToken);
    Task<bool> TakeBillBackAsync(Actor actor, Guid billId, string reason, CancellationToken cancellationToken);

    Task<IReadOnlyList<OutsidePaymentView>> PaymentsAsync(Actor actor, CancellationToken cancellationToken);

    /// <summary>Refuses what looks like the same money again, unless the person says that it is another payment.</summary>
    Task<Guid?> NotePaymentAsync(Actor actor, Guid insurerId, Guid creationKey, ReceivedFacts facts, IReadOnlyList<(Guid BillId, decimal Amount)> parts, bool isAnother, CancellationToken cancellationToken);
    Task<bool> TakePaymentBackAsync(Actor actor, Guid paymentId, string reason, CancellationToken cancellationToken);
}
