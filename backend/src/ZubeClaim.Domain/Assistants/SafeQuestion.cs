using System.Text.RegularExpressions;

namespace ZubeClaim.Domain.Assistants;

public enum Metric
{
    ClaimsReceived,
    ClaimsApproved,
    ClaimsRefused,
    ClaimsOpen,
    AppealsReceived,
    AmountClaimed,
    AmountPaid,
    DaysToDecision,
    PaymentsWithoutAnswer,
}

public enum Period
{
    Today,
    ThisMonth,
    LastMonth,
    Last30Days,
    Last90Days,
    ThisYear,
    AllTime,
}

public sealed record SafeQuestion(Metric Metric, Period Period);

/// <summary>
/// Turns a typed question into one entry of a fixed list. Neither a person nor a language model can ask for anything else:
/// there is no way to name a table, a person or another organization.
/// </summary>
public static partial class QuestionReader
{
    /// <summary>The only words that may ever leave this computer. Everything else, such as a name, is left out.</summary>
    public static readonly IReadOnlySet<string> KnownWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "a", "about", "all", "amount", "an", "and", "answer", "answers", "any", "appeal", "appealed", "appeals", "approve", "approved", "are", "asked", "average", "before", "below", "between", "bills",
        "claim", "claimed", "claims", "clinics", "closed", "come", "came", "compare", "cost", "count", "current", "currently", "day", "days", "decide", "decided", "decision", "decisions", "denied", "did", "do", "does",
        "ever", "far", "finished", "for", "from", "get", "got", "has", "have", "how", "in", "insurer", "is", "it", "last", "long", "lost", "many", "mean", "money", "month", "months", "much", "naira", "new", "no", "not",
        "now", "number", "of", "on", "open", "our", "out", "outstanding", "over", "paid", "partly", "past", "pay", "payment", "payments", "pending", "previous", "processed", "quarter", "quickly", "received", "refuse", "refused",
        "rejected", "reply", "review", "reviewed", "sent", "show", "since", "slow", "so", "spend", "spent", "still", "stuck", "submitted", "sum", "take", "takes", "tell", "that", "the", "this", "time", "to", "today", "total",
        "totals", "turned", "unanswered", "until", "us", "value", "waiting", "was", "we", "week", "were", "what", "when", "which", "with", "without", "worth", "year", "yet", "down", "away",
        "0", "1", "2", "3", "6", "7", "12", "30", "60", "90", "180", "365",
    };

    /// <summary>True when the text holds something that belongs to a person. The question is then stopped, not cleaned.</summary>
    public static bool HoldsPrivateDetail(string text) => Private().IsMatch(text);

    /// <summary>Only known words, in order. Unknown ones become "...", so the sentence keeps its shape.</summary>
    public static string OnlyKnownWords(string text) =>
        string.Join(' ', Word().Matches(text).Select(w => KnownWords.Contains(w.Value) ? w.Value.ToLowerInvariant() : "...")).Trim();

    /// <summary>Understands common wording without any language model. Null when it is not sure.</summary>
    public static SafeQuestion? Read(string text)
    {
        List<Metric> found = [];
        Add(Appeals(), Metric.AppealsReceived);
        Add(Lost(), Metric.PaymentsWithoutAnswer);
        if (found.Count == 0 && Unsure().IsMatch(NotDecided().Replace(text, " ")))
        {
            return null; // "not refused", "per clinic" or "why" would change the meaning
        }

        Add(Duration(), Metric.DaysToDecision);
        if (found.Count == 0)
        {
            Add(Refused(), Metric.ClaimsRefused);
            Add(Approved(), Metric.ClaimsApproved);
            Add(Paid(), Metric.AmountPaid);
            Add(Open(), Metric.ClaimsOpen);
        }

        if (found.Count == 0)
        {
            Add(Claimed(), Metric.AmountClaimed);
        }

        if (found.Count == 0)
        {
            // "Claims" alone is not enough: every other word must be harmless too, or we would answer a different question.
            Add(OnlyReceived(), Metric.ClaimsReceived);
        }

        return found.Count == 1 && ReadPeriod(text) is { } period ? new SafeQuestion(found[0], period) : null;

        void Add(Regex pattern, Metric metric)
        {
            if (pattern.IsMatch(text))
            {
                found.Add(metric);
            }
        }
    }

    private static Period? ReadPeriod(string text)
    {
        List<Period> periods = [];
        foreach (var (pattern, period) in new[]
        {
            (TodayWord(), Period.Today), (LastMonthWords(), Period.LastMonth), (ThisMonthWords(), Period.ThisMonth), (Thirty(), Period.Last30Days),
            (Ninety(), Period.Last90Days), (Year(), Period.ThisYear),
        })
        {
            if (pattern.IsMatch(text))
            {
                periods.Add(period);
            }
        }

        return periods.Count switch { 0 => AnyTime().IsMatch(text) ? null : Period.AllTime, 1 => periods[0], _ => null };
    }

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"[^\s@]+@[^\s@]+|\b[A-Z]{2,}-[A-Z0-9-]*\d|\d{4,}|[0-9a-f]{8}-[0-9a-f]{4}", Options)]
    private static partial Regex Private();
    [GeneratedRegex("[A-Za-z0-9]+")]
    private static partial Regex Word();
    [GeneratedRegex(@"\bappeal", Options)]
    private static partial Regex Appeals();
    [GeneratedRegex(@"payments?\b.*\b(without|no)\s+(an?\s+|any\s+)?answer|unanswered payment|lost payment|stuck payment", Options)]
    private static partial Regex Lost();
    [GeneratedRegex(@"how long|how quickly|average time|\bdays? (to|until|does|do)\b", Options)]
    private static partial Regex Duration();
    [GeneratedRegex(@"\b(refus|den(y|ied)|reject|turned? down)", Options)]
    private static partial Regex Refused();
    [GeneratedRegex(@"\bapprov", Options)]
    private static partial Regex Approved();
    [GeneratedRegex(@"\b(paid|pay|spent|spend|payments?)\b", Options)]
    private static partial Regex Paid();
    [GeneratedRegex(@"\b(open|waiting|pending|outstanding|not (yet )?decided)\b", Options)]
    private static partial Regex Open();
    [GeneratedRegex(@"\b(amount|value|worth|how much|total)\b.*\bclaim|\bclaimed\b", Options)]
    private static partial Regex Claimed();
    [GeneratedRegex(@"\A(?=.*\bclaims?\b)(?:\W*\b(?:how|many|number|of|count|total|the|a|all|new|claims?|did|do|does|have|has|had|we|us|our|you|get|got|receive|received|come|came|in|were|was|are|there|been|submitted|sent|arrived?|so|far|for|from|during|this|last|current|previous|month|year|today|past|30|90|3|three|days|months|quarter)\b)+\W*\z", Options)]
    private static partial Regex OnlyReceived();
    [GeneratedRegex(@"\b(not|never|no|none|except|per|each|by|who|whose|why|which|versus|vs|than)\b|n't\b", Options)]
    private static partial Regex Unsure();
    [GeneratedRegex(@"\bnot (yet )?decided\b", Options)]
    private static partial Regex NotDecided();
    [GeneratedRegex(@"\btoday\b", Options)]
    private static partial Regex TodayWord();
    [GeneratedRegex(@"\b(last|previous) month\b", Options)]
    private static partial Regex LastMonthWords();
    [GeneratedRegex(@"\b(this|current) month\b", Options)]
    private static partial Regex ThisMonthWords();
    [GeneratedRegex(@"\b30 days\b", Options)]
    private static partial Regex Thirty();
    [GeneratedRegex(@"\b(90 days|3 months|three months|quarter)\b", Options)]
    private static partial Regex Ninety();
    [GeneratedRegex(@"\bthis year\b", Options)]
    private static partial Regex Year();
    // A time was mentioned that is not on our list: better to ask than to answer another question.
    [GeneratedRegex(@"\b(week|yesterday|last year|months?|days ago|since|before|between|january|february|march|april|may|june|july|august|september|october|november|december|\d+ days)\b", Options)]
    private static partial Regex AnyTime();
}
