using System.Globalization;
using System.Text.RegularExpressions;

namespace ZubeClaim.Domain.Assistants;

public sealed record SummarySentence(string Text, IReadOnlyList<string> Facts, bool AddedByRules = false);

/// <summary>
/// Decides whether a language model's sentences may be shown. A sentence must name its facts, may use only their numbers,
/// must not contradict them, and must not decide, advise or accuse. One bad sentence rejects the whole answer.
/// </summary>
public static partial class SummaryCheck
{
    public const int MostSentences = 8;
    private const int LongestSentence = 320;

    private static readonly Dictionary<string, decimal> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        ["zero"] = 0, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10,
        ["eleven"] = 11, ["twelve"] = 12, ["twenty"] = 20, ["hundred"] = 100, ["thousand"] = 1000, ["million"] = 1_000_000, ["half"] = 0.5m, ["double"] = 2, ["twice"] = 2,
    };

    // Pairs that must not be swapped: when a sentence uses the first pattern, a cited fact must use it too.
    private static readonly (Regex Said, Regex Known)[] MustBeKnown =
    [
        (NotCovered(), NotCovered()), (Unknown(), Unknown()), (Unclear(), NotClear()), (Differs(), Differs()), (NotRead(), NotRead()), (SameTwice(), SameTwice()),
        (NoDocument(), NoDocument()), (Appeal(), Appeal()), (Missing(), Missing()),
    ];

    /// <summary>Null when everything holds; otherwise one fixed word for the record.</summary>
    public static string? FindProblem(IReadOnlyList<SummarySentence> sentences, IReadOnlyList<Fact> facts)
    {
        if (sentences.Count is 0 or > MostSentences)
        {
            return "WrongLength";
        }

        foreach (var sentence in sentences)
        {
            if (sentence.Text.Length is < 5 or > LongestSentence || sentence.Text.Any(c => char.IsControl(c) || c is '<' or '>' or '{' or '}') || Link().IsMatch(sentence.Text))
            {
                return "WrongForm";
            }

            var cited = facts.Where(f => sentence.Facts.Contains(f.Id)).ToList();
            if (cited.Count == 0 || cited.Count != sentence.Facts.Distinct().Count())
            {
                return "NoSource";
            }

            if (Judging().IsMatch(sentence.Text))
            {
                return "Judging";
            }

            var known = cited.SelectMany(f => Numbers(f.Text)).ToHashSet();
            if (Numbers(sentence.Text).Any(n => !known.Contains(n)))
            {
                return "WrongNumber";
            }

            // "Not listed, so cover is unknown" is not the same as "not covered". Only that phrase is set aside, and only when a fact says so.
            var said = cited.Any(f => Unknown().IsMatch(f.Text)) ? CoverUnknown().Replace(sentence.Text, "unknown") : sentence.Text;
            if (MustBeKnown.Any(p => p.Said.IsMatch(said) && !cited.Any(f => p.Known.IsMatch(f.Text)))
                || (Covered().IsMatch(said) && !NotCovered().IsMatch(said) && !cited.Any(f => f.Text.Contains("The plan covers it", StringComparison.Ordinal)))
                || (Matches().IsMatch(sentence.Text) && !Differs().IsMatch(sentence.Text) && !cited.Any(f => f.Text.Contains("matches the claim", StringComparison.Ordinal))))
            {
                return "Contradiction";
            }
        }

        return null;
    }

    /// <summary>Adds every important fact that the sentences left out, in our own words. Nothing important can be lost.</summary>
    public static IReadOnlyList<SummarySentence> Complete(IReadOnlyList<SummarySentence> sentences, IReadOnlyList<Fact> facts)
    {
        var said = sentences.SelectMany(s => s.Facts).ToHashSet();
        return [.. sentences, .. facts.Where(f => f.Important && !said.Contains(f.Id)).Select(f => new SummarySentence(f.Text, [f.Id], true))];
    }

    /// <summary>The summary without a language model: what the claim is, then every problem, then the plan and the money.</summary>
    public static IReadOnlyList<SummarySentence> BuiltIn(IReadOnlyList<Fact> facts) =>
        [.. facts.Where(f => f.Important).OrderBy(f => f.Kind switch { FactKind.Claim => 0, FactKind.Eligibility => 2, _ => 1 })
            .Select(f => new SummarySentence(f.Text, [f.Id], true))];

    /// <summary>Models sometimes repeat the ids inside the sentence. They are shown next to it already.</summary>
    public static string WithoutReferences(string text) => Spaces().Replace(Bracketed().Replace(text, string.Empty), " ").Trim();

    [GeneratedRegex(@"\s*[\[(]F\d+(?:\s*,\s*F\d+)*[\])]", RegexOptions.CultureInvariant)]
    private static partial Regex Bracketed();
    [GeneratedRegex(@"\s{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();

    private static IEnumerable<decimal> Numbers(string text)
    {
        var plain = Reference().Replace(text, " ");
        foreach (Match number in Digits().Matches(plain))
        {
            yield return decimal.Parse(number.Value.Replace(",", string.Empty, StringComparison.Ordinal), CultureInfo.InvariantCulture);
        }

        foreach (Match word in Letters().Matches(plain))
        {
            if (Words.TryGetValue(word.Value, out var value) && !SameTwice().IsMatch(plain))
            {
                yield return value;
            }
        }
    }

    [GeneratedRegex(@"\d+(?:,\d{3})*(?:\.\d+)?", RegexOptions.CultureInvariant)]
    private static partial Regex Digits();
    [GeneratedRegex(@"\[?\bF\d+\b\]?", RegexOptions.CultureInvariant)]
    private static partial Regex Reference();
    [GeneratedRegex("[A-Za-z]+", RegexOptions.CultureInvariant)]
    private static partial Regex Letters();
    [GeneratedRegex(@"https?:|www\.|\]\(|@", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Link();
    [GeneratedRegex(@"\b(approved?|approves|approving|reject\w*|den(y|ied|ies|ial)|refus\w*|declin\w*|should|must|recommend\w*|advis\w*|suggest\w*|fraud\w*|suspicious\w*|cheat\w*|fake\w*|guilty|dishonest\w*|diagnos\w*|legitimate|genuine|safe to pay|pay (it|this)|valid claim)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Judging();
    [GeneratedRegex(@"\b(not|n't|isn't|never|no)\b[^.]{0,30}\bcover(s|ed|age)?\b|\bexclud\w*|\buncovered\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotCovered();
    [GeneratedRegex(@"\bcover(s|ed)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Covered();
    [GeneratedRegex(@"\bunknown\b|\bnot list(ed)?\b|\bunlisted\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Unknown();
    [GeneratedRegex(@"\b(not|n't) list(ed)?[^.;]{0,20}\b(cover(age)?|it) (is|remains) unknown\b(\s+(whether|if)[^.;]{0,25}\bcovered\b)?|\bunknown (whether|if)[^.;]{0,25}\bcovered\b|\bcover(age)? (is|remains) unknown\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CoverUnknown();
    [GeneratedRegex(@"\bunclear\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Unclear();
    [GeneratedRegex(@"\bunknown\b|\bnot clearly\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotClear();
    [GeneratedRegex(@"\bdiffer\w*|\bmismatch\w*|\b(not|n't) (match|agree)\w*|\bconflict\w*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Differs();
    [GeneratedRegex(@"\bmatch(es|ed|ing)?\b|\bagrees?\b|\bconsistent\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Matches();
    [GeneratedRegex(@"\b(not|n't) be read\b|\bunreadable\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotRead();
    [GeneratedRegex(@"same bill|duplicate\w*|bill(ed)? twice", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SameTwice();
    [GeneratedRegex(@"\bno (supporting )?document", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NoDocument();
    [GeneratedRegex(@"\bappeal\w*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Appeal();
    [GeneratedRegex(@"\bdoes(n't| not) appear\b|\bnot clearly\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Missing();
}
