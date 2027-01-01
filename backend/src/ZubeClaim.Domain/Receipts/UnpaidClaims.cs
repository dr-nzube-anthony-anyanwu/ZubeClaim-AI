namespace ZubeClaim.Domain.Receipts;

/// <summary>Whose turn it is. The three amounts mean different things, so they are never added up.</summary>
public enum MoneyPart
{
    /// <summary>No decision yet. The amount is what the clinic billed.</summary>
    WithInsurer,

    /// <summary>A question to answer, or an offered part to accept.</summary>
    YourTurn,

    /// <summary>The insurer agreed, but the money, or a part of it, is not noted as arrived.</summary>
    Agreed,
}

public enum MoneyAge
{
    UpTo30,
    UpTo60,
    UpTo90,
    Over90,
}

public enum MoneyDifferenceKind
{
    /// <summary>The insurer says it paid. Nothing is noted.</summary>
    NothingArrived,
    TooLittle,
    TooMuch,
}

/// <summary>Since: the day the insurer says it paid, or the day the last money arrived.</summary>
public sealed record MoneyDifference(MoneyDifferenceKind Kind, decimal Amount, DateOnly Since);

public static class UnpaidClaims
{
    /// <summary>From the day the claim was first sent. Questions and appeals do not make it younger.</summary>
    public static MoneyAge Age(DateOnly sentOn, DateOnly today) => (today.DayNumber - sentOn.DayNumber) switch
    {
        <= 30 => MoneyAge.UpTo30,
        <= 60 => MoneyAge.UpTo60,
        <= 90 => MoneyAge.UpTo90,
        _ => MoneyAge.Over90,
    };

    /// <summary>Compares what was agreed with what the clinic noted. It only tells, and never changes anything.</summary>
    public static MoneyDifference? Compare(decimal agreed, decimal arrived, DateOnly? insurerPaidOn, DateOnly? lastArrivedOn) =>
        arrived == agreed ? null
        : lastArrivedOn is not { } arrivedOn ? (insurerPaidOn is { } paidOn ? new MoneyDifference(MoneyDifferenceKind.NothingArrived, agreed, paidOn) : null)
        : arrived < agreed ? new MoneyDifference(MoneyDifferenceKind.TooLittle, agreed - arrived, arrivedOn)
        : new MoneyDifference(MoneyDifferenceKind.TooMuch, arrived - agreed, arrivedOn);
}
