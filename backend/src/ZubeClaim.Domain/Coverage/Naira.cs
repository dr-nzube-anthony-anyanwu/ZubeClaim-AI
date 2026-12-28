namespace ZubeClaim.Domain.Coverage;

/// <summary>
/// Money rules in one place. Amounts are decimal, never floating point: 0.1 + 0.2 must be exactly 0.3.
/// </summary>
public static class Naira
{
    public const string Currency = "NGN";
    public const decimal Largest = 1_000_000_000_000m;

    public static decimal Require(decimal amount, string name) =>
        amount is >= 0 and <= Largest && decimal.Round(amount, 2) == amount
            ? amount
            : throw new DomainRuleException($"The {name} must be zero or more, with at most two decimal places.");

    /// <summary>
    /// Splits a price. Only the member's part is rounded; the insurer pays the rest, so the two always add up.
    /// </summary>
    public static (decimal Member, decimal Insurer) Split(decimal price, decimal memberPercent)
    {
        var member = decimal.Round(price * memberPercent / 100m, 2, MidpointRounding.AwayFromZero);
        return (member, price - member);
    }
}
