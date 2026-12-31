namespace ZubeClaim.Domain.Settlements;

public enum DifferenceKind
{
    /// <summary>The service paid, but we never heard the answer. Check the payment to record it.</summary>
    PaidButNotRecorded,

    /// <summary>We say it was paid; the service does not know it. A person must investigate.</summary>
    RecordedButUnknownToService,
    AmountDiffers,

    /// <summary>The service has a payment that we never prepared.</summary>
    UnknownToUs,
}

public sealed record OurPayment(Guid Id, SettlementKind Kind, SettlementState State, decimal Amount, string? Reference);
public sealed record ServicePayment(Guid Key, SettlementKind Kind, decimal Amount, string Reference);
public sealed record Difference(Guid SettlementId, DifferenceKind Kind, decimal? Ours, decimal? Theirs);

public static class Reconciliation
{
    /// <summary>Compares both lists. It reports differences and never changes anything by itself.</summary>
    public static (int Matched, IReadOnlyList<Difference> Differences) Compare(
        IReadOnlyList<OurPayment> ours, IReadOnlyList<ServicePayment> theirs)
    {
        var service = theirs.ToDictionary(p => p.Key);
        var known = ours.Select(p => p.Id).ToHashSet();
        var matched = 0;
        List<Difference> differences = [];
        foreach (var payment in ours)
        {
            var paid = payment.State is SettlementState.Paid;
            if (!service.TryGetValue(payment.Id, out var match))
            {
                if (paid)
                {
                    differences.Add(new Difference(payment.Id, DifferenceKind.RecordedButUnknownToService, payment.Amount, null));
                }
            }
            else if (match.Amount != payment.Amount || match.Kind != payment.Kind)
            {
                differences.Add(new Difference(payment.Id, DifferenceKind.AmountDiffers, payment.Amount, match.Amount));
            }
            else if (!paid || payment.Reference != match.Reference)
            {
                differences.Add(new Difference(payment.Id, DifferenceKind.PaidButNotRecorded, null, match.Amount));
            }
            else
            {
                matched++;
            }
        }

        differences.AddRange(theirs.Where(p => !known.Contains(p.Key))
            .Select(p => new Difference(p.Key, DifferenceKind.UnknownToUs, null, p.Amount)));
        return (matched, differences);
    }
}

/// <summary>A record that somebody compared the books, and what they found.</summary>
public sealed class ReconciliationRun
{
    private ReconciliationRun() { }

    public Guid Id { get; private set; }
    public Guid InsurerId { get; private set; }
    public Guid By { get; private set; }
    public DateTimeOffset At { get; private set; }
    public int Matched { get; private set; }
    public int Different { get; private set; }

    public static ReconciliationRun Create(Guid insurerId, Guid by, int matched, int different, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        InsurerId = insurerId,
        By = by,
        At = now,
        Matched = matched,
        Different = different,
    };
}

/// <summary>Choices an insurer's administrator can change.</summary>
public sealed class InsurerSettings
{
    public const decimal DefaultSecondApprovalAbove = 250_000m;
    public const int DefaultAuthorizationDays = 30;

    private InsurerSettings() { }

    public Guid InsurerId { get; private set; }
    public decimal SecondApprovalAbove { get; private set; }

    /// <summary>How long an approved authorization can be used.</summary>
    public int AuthorizationDays { get; private set; }

    /// <summary>How long this insurer takes to answer a request, by its own promise.</summary>
    public int AnswerHours { get; private set; } = Authorizations.AnswerTime.DefaultHours;
    public int LateDays { get; private set; } = Authorizations.AnswerTime.DefaultLateDays;

    /// <summary>For new requests. The ones that wait already keep their time.</summary>
    public void ChangeAnswerTime(int hours, int lateDays) =>
        (AnswerHours, LateDays) = (Authorizations.AnswerTime.RequireHours(hours), Authorizations.AnswerTime.RequireLateDays(lateDays));

    public static InsurerSettings Create(Guid insurerId, decimal secondApprovalAbove = DefaultSecondApprovalAbove, int authorizationDays = DefaultAuthorizationDays) => new()
    {
        InsurerId = insurerId,
        SecondApprovalAbove = Coverage.Naira.Require(secondApprovalAbove, "amount"),
        AuthorizationDays = RequireDays(authorizationDays),
    };

    public void ChangeDays(int days) => AuthorizationDays = RequireDays(days);

    private static int RequireDays(int days) => days is >= 7 and <= 90
        ? days
        : throw new DomainRuleException("An authorization can be valid for 7 to 90 days.");

    public void Change(decimal secondApprovalAbove) => SecondApprovalAbove = Coverage.Naira.Require(secondApprovalAbove, "amount");
}
