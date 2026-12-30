using System.Globalization;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Intelligence;

namespace ZubeClaim.Domain.Assistants;

public enum FactKind
{
    Claim,
    Eligibility,
    Validation,
    Documentation,
    Document,
    Risk,
}

/// <summary>
/// One statement that our own exact code made. The text is all a language model ever sees, so it holds only codes from the
/// plan, amounts, counts and rule results: never a name, a number of a person, a date, or words somebody typed (ADR-029).
/// </summary>
public sealed record Fact(string Id, FactKind Kind, string Text, bool Important);

public sealed record SummaryLine(string Label, int Quantity, decimal UnitPrice, decimal? PlanPrice, CoverageOutcome Outcome, CoverageReason Reason,
    int? UnitsLeft = null, decimal? AmountLeft = null);
public sealed record SummaryDocument(ReadingStatus? Status, IReadOnlyList<ValueName> Differs, IReadOnlyList<ValueName> NotFound, IReadOnlyList<string> ServicesFound);
public sealed record SummaryHint(HintKind Kind, HintStrength Strength, bool Answered);

/// <summary>Everything the assistants may look at. Building it already removes everything personal.</summary>
public sealed record SummaryCase(IReadOnlyList<SummaryLine> Lines, decimal Total, decimal Expected, decimal LimitLeft, decimal SecondApprovalAbove,
    int DaysUntilSubmitted, int Version, decimal? EarlierAllowed, IReadOnlyList<SummaryDocument> Documents, IReadOnlyList<SummaryHint> Hints, bool StillChecking);

/// <summary>The assistants that need no language model. Each looks at one side of the claim and states facts.</summary>
public static class FactAssistants
{
    /// <summary>Orchestrator: what this claim is.</summary>
    public static IEnumerable<(FactKind, string, bool)> Claim(SummaryCase c)
    {
        yield return (FactKind.Claim, $"The claim has {Count(c.Lines.Count, "service")} for {Money(c.Total)} in total.", true);
        if (c.Version > 1)
        {
            yield return (FactKind.Claim, $"This is version {c.Version}, sent after a question from the insurer.", false);
        }

        if (c.EarlierAllowed is { } earlier)
        {
            yield return (FactKind.Claim, $"This is an appeal. The earlier decision allowed {Money(earlier)}.", true);
        }

        if (c.DaysUntilSubmitted > 30)
        {
            yield return (FactKind.Claim, $"It was submitted {c.DaysUntilSubmitted} days after the service.", false);
        }
    }

    /// <summary>Eligibility: what the plan says about each service. The answers come from the coverage rules.</summary>
    public static IEnumerable<(FactKind, string, bool)> Eligibility(SummaryCase c)
    {
        foreach (var line in c.Lines)
        {
            var start = $"{line.Label}: {line.Quantity} at {Money(line.UnitPrice)} each.";
            yield return line.Outcome switch
            {
                CoverageOutcome.Covered => (FactKind.Eligibility, $"{start} The plan covers it, up to {Money(line.PlanPrice!.Value)} each.", line.UnitPrice > line.PlanPrice),
                CoverageOutcome.NotCovered => (FactKind.Eligibility, $"{start} The plan does not cover it: {Reason(line.Reason)}.", true),
                _ => (FactKind.Eligibility, $"{start} The plan does not list it, so it is unknown whether it is covered.", true),
            };
        }

        foreach (var line in c.Lines.Where(l => l.Outcome is CoverageOutcome.Covered))
        {
            if (line.UnitsLeft is { } units && units < line.Quantity)
            {
                yield return (FactKind.Eligibility, $"{line.Label}: the benefit has only {Count(units, "piece")} left.", true);
            }

            if (line.AmountLeft is { } left && left < Math.Min(line.UnitPrice, line.PlanPrice!.Value) * line.Quantity)
            {
                yield return (FactKind.Eligibility, $"{line.Label}: the benefit has {Money(left)} left for the insurer's part.", true);
            }
        }

        yield return (FactKind.Eligibility, $"Within the plan's prices{(c.Lines.Any(l => l.UnitsLeft is not null || l.AmountLeft is not null) ? " and before the benefit limits" : "")}, the insurer would pay {Money(c.Expected)}"
            + (c.Lines.Any(l => l.Outcome is CoverageOutcome.Unknown) ? ", not counting services that the plan does not list." : "."), true);
        if (c.Expected > c.LimitLeft)
        {
            yield return (FactKind.Eligibility, $"Only {Money(c.LimitLeft)} of the yearly limit is left, which is less than that.", true);
        }

        if (c.Expected > c.SecondApprovalAbove)
        {
            yield return (FactKind.Eligibility, "The amount needs a second approval.", true);
        }
    }

    /// <summary>Validation: what is missing before a person can judge.</summary>
    public static IEnumerable<(FactKind, string, bool)> Validation(SummaryCase c)
    {
        if (c.Documents.Count == 0)
        {
            yield return (FactKind.Validation, "There is no document.", true);
        }

        if (c.StillChecking || c.Documents.Any(d => d.Status is null))
        {
            yield return (FactKind.Validation, "The automatic checks are not finished, so something may be missing here.", true);
        }

        var open = c.Hints.Count(h => h is { Strength: HintStrength.Strong, Answered: false });
        if (open > 0)
        {
            yield return (FactKind.Validation, $"{Count(open, "strong hint")} still need an answer from the reviewer.".Replace("1 strong hint still need ", "1 strong hint still needs ", StringComparison.Ordinal), true);
        }
    }

    /// <summary>Documentation: whether the papers support what was claimed. It never judges treatment.</summary>
    public static IEnumerable<(FactKind, string, bool)> Documentation(SummaryCase c)
    {
        if (!c.Documents.Any(d => d.Status is ReadingStatus.Read && d.ServicesFound.Count > 0))
        {
            yield break;
        }

        foreach (var line in c.Lines.Where(l => !c.Documents.Any(d => d.ServicesFound.Contains(l.Label))))
        {
            yield return (FactKind.Documentation, $"{line.Label} does not appear in any document that was read.", true);
        }
    }

    /// <summary>Documents: what was read, and whether it agrees.</summary>
    public static IEnumerable<(FactKind, string, bool)> Documents(SummaryCase c)
    {
        for (var i = 0; i < c.Documents.Count; i++)
        {
            var (document, name) = (c.Documents[i], $"Document {i + 1}");
            if (document.Status is not { } status)
            {
                continue; // validation already says that something is missing
            }

            if (status is not ReadingStatus.Read)
            {
                yield return (FactKind.Document, $"{name} could not be read by the computer.", true);
            }
            else if (document.Differs.Count > 0)
            {
                yield return (FactKind.Document, $"{name} differs from the claim: {string.Join(", ", document.Differs.Distinct().Select(Name))}.", true);
            }
            else
            {
                yield return (FactKind.Document, $"{name} matches the claim in everything that was found.", false);
            }

            if (status is ReadingStatus.Read && document.NotFound.Count > 0)
            {
                yield return (FactKind.Document, $"{name} does not clearly show: {string.Join(", ", document.NotFound.Distinct().Select(Name))}.", false);
            }
        }
    }

    /// <summary>Risk: the hints from the clear rules and the learned model, in the same careful words.</summary>
    public static IEnumerable<(FactKind, string, bool)> Risk(SummaryCase c) => c.Hints
        .Where(h => h.Kind is not (HintKind.DocumentDiffers or HintKind.DocumentNotReadable)) // already said by the document assistant
        .Select(h => (FactKind.Risk, $"Worth a closer look: {HintWords(h.Kind)}.", h.Strength is HintStrength.Strong));

    public static IReadOnlyList<Fact> Number(IEnumerable<(FactKind Kind, string Text, bool Important)> found) =>
        [.. found.Select((f, i) => new Fact($"F{i + 1}", f.Kind, f.Text, f.Important))];

    public static string HintWords(HintKind kind) => kind switch
    {
        HintKind.SameBillTwice => "it looks like the same bill twice",
        HintKind.SimilarBill => "another claim is similar",
        HintKind.PriceFarAbovePlan => "a price is far above the plan",
        HintKind.ManyVisits => "there are many visits in a short time",
        HintKind.JustBelowSecondApproval => "the amount is just below the second approval",
        HintKind.SplitBill => "it may be one bill in parts",
        HintKind.MayOverlap => "two services may be the same thing, such as both eyes and one eye, or glasses and their parts",
        HintKind.UnusualPattern => "a learned model finds the numbers unusual, which is a weak sign",
        HintKind.DocumentDiffers => "a document differs from the claim",
        _ => "a document could not be read",
    };

    private static string Reason(CoverageReason reason) => reason switch
    {
        CoverageReason.ServiceNotCovered => "the service is excluded",
        CoverageReason.WaitingPeriod => "the waiting period was not over",
        CoverageReason.BenefitUsedUp => "the benefit is used up",
        CoverageReason.YearlyLimitUsedUp => "the yearly limit is used up",
        CoverageReason.AuthorizationMissing => "it needs an authorization and has none that fits",
        CoverageReason.ExtraWithoutLens => "it is an extra, and no lens is paid",
        CoverageReason.NoContractOnDate => "the clinic had no contract that day",
        CoverageReason.PlanNotEffective => "the plan was not in force",
        _ => "the person was not enrolled that day",
    };

    private static string Name(ValueName name) => name switch
    {
        ValueName.ClinicName => "clinic",
        ValueName.MemberNumber => "member number",
        ValueName.ServiceDate => "date of service",
        ValueName.Total => "total",
        _ => "services",
    };

    private static string Count(int count, string word) => count == 1 ? $"1 {word}" : $"{count} {word}s";
    private static string Money(decimal amount) => "NGN " + amount.ToString("#,##0.00", CultureInfo.InvariantCulture);
}
