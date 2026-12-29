namespace ZubeClaim.Domain.Coverage;

/// <summary>What the member pays: a percentage, or a fixed amount once per service line and never more than the line itself.</summary>
public readonly record struct MemberShare(decimal Percent, decimal? Fixed = null);

/// <summary>
/// Money rules in one place. Amounts are decimal, never floating point: 0.1 + 0.2 must be exactly 0.3.
/// </summary>
public static class Naira
{
    public const string Currency = "NGN";
    public const decimal Largest = 1_000_000_000_000m;
    private const decimal Kobo = 0.01m;

    public static decimal Require(decimal amount, string name) =>
        amount is >= 0 and <= Largest && decimal.Round(amount, 2) == amount
            ? amount
            : throw new DomainRuleException($"The {name} must be zero or more, with at most two decimal places.");

    /// <summary>
    /// Splits a price. Only the member's part is rounded; the insurer pays the rest, so the two always add up.
    /// </summary>
    public static (decimal Member, decimal Insurer) Split(decimal price, MemberShare share)
    {
        var member = share.Fixed is { } amount
            ? Math.Min(amount, price)
            : decimal.Round(price * share.Percent / 100m, 2, MidpointRounding.AwayFromZero);
        return (member, price - member);
    }

    /// <summary>The highest amount, up to <paramref name="most"/>, of which the insurer's part still fits into what is left.</summary>
    public static decimal MostWithin(decimal most, decimal insurerLeft, MemberShare share)
    {
        if (Split(most, share).Insurer <= insurerLeft)
        {
            return most;
        }

        if (insurerLeft <= 0)
        {
            return 0m;
        }

        // Close enough by division, exact by the last kobo.
        var amount = share.Fixed is { } paid ? insurerLeft + paid : decimal.Floor(insurerLeft / (100m - share.Percent) * 100m * 100m) / 100m;
        while (Split(amount, share).Insurer > insurerLeft)
        {
            amount -= Kobo;
        }

        while (amount + Kobo <= most && Split(amount + Kobo, share).Insurer <= insurerLeft)
        {
            amount += Kobo;
        }

        return Math.Min(amount, most);
    }
}
