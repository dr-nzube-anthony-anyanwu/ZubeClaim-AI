using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Outside;

namespace ZubeClaim.Domain.Receipts;

/// <summary>What is true for every note about money: for claims on ZubeClaim, and for bills to insurers outside it (ADR-043).</summary>
internal static class MoneyNote
{
    public const int MostParts = 100;
    public const int OldestDays = 730;

    /// <param name="thing">What the money was for: "claim" or "bill".</param>
    public static void Check(ReceivedFacts facts, IReadOnlyList<(Guid Id, decimal Amount)> parts, string thing, DateTimeOffset now)
    {
        var today = BusinessCalendar.Today(now);
        if (Naira.Require(facts.Amount, "amount that arrived") == 0)
        {
            throw new DomainRuleException("Enter how much arrived.");
        }

        if (facts.ArrivedOn > today || facts.ArrivedOn < today.AddDays(-OldestDays))
        {
            throw new DomainRuleException("The day must be today or in the last two years.");
        }

        if (parts.Count > MostParts || parts.Select(p => p.Id).Distinct().Count() != parts.Count || parts.Any(p => Naira.Require(p.Amount, $"amount of a {thing}") == 0))
        {
            throw new DomainRuleException($"Name each {thing} once, with an amount, and at most {MostParts} {thing}s.");
        }

        if (parts.Sum(p => p.Amount) > facts.Amount)
        {
            throw new DomainRuleException($"The {thing}s add up to more than what arrived.");
        }
    }

    public static string? Reference(string? text) => string.IsNullOrWhiteSpace(text) ? null : OutsideText.Require(text, "reference", 60);

    /// <summary>Probably the same money from one insurer, written down a second time: the same amount and reference, or the same day without one.</summary>
    public static bool IsSimilar(ReceivedFacts one, ReceivedFacts other) => one.Amount == other.Amount
        && (one.Reference is null || other.Reference is null ? one.ArrivedOn == other.ArrivedOn : string.Equals(one.Reference, other.Reference, StringComparison.OrdinalIgnoreCase));

    public static string ReasonToTakeBack(string reason, bool wasTakenBack) =>
        wasTakenBack ? throw new ClaimConflictException("This note was already taken back.")
        : reason.Trim().Length < 5 ? throw new DomainRuleException("Say in a few words why, with at least 5 letters.")
        : OutsideText.Require(reason, "reason", 300);
}
