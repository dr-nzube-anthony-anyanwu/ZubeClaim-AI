using System.Text.Json;
using ZubeClaim.Application.Assistants;
using ZubeClaim.Domain.Assistants;

namespace ZubeClaim.Infrastructure.Assistants;

/// <summary>What the writing assistant is asked, and how its answer is read.</summary>
public static class SummaryPrompt
{
    public const string Version = "summary-2";

    private const string Instructions = """
        You write a short summary of a health insurance claim for a claims reviewer in Nigeria. The reviewer decides; you only describe.
        You get numbered facts. They are the only truth you have.
        Rules:
        - Use 3 to 5 short, plain English sentences, at most 60 words together. The reviewer has little time.
        - First sentence: what the claim is and its total. Then every problem: missing, different, unread or uncovered things, hints and open questions. Last: what the insurer would pay.
        - Leave out what is in order, such as documents that match or prices within the plan. Never leave out a problem.
        - Keep separate facts separate. Do not mix facts into a new meaning.
        - Every sentence lists the ids of all facts it uses.
        - Use only numbers that appear in the facts you list, written the same way. Do not calculate.
        - Never say or hint what the reviewer should decide. Never write that something is approved, refused, fraudulent, suspicious, valid or safe.
        - Never add a cause, an excuse, medical advice or anything that is not in the facts.
        """;

    private const string Schema = """
        {"type":"object","additionalProperties":false,"required":["sentences"],"properties":{"sentences":{"type":"array","items":{"type":"object","additionalProperties":false,"required":["text","facts"],"properties":{"text":{"type":"string"},"facts":{"type":"array","items":{"type":"string"}}}}}}}
        """;

    /// <summary>More services, documents or contradictions need a stronger model.</summary>
    public static ModelRoute Choose(IReadOnlyList<Fact> facts) =>
        facts.Count > 14 || facts.Count(f => f is { Important: true, Kind: FactKind.Risk or FactKind.Document or FactKind.Validation or FactKind.Documentation }) >= 3
            ? ModelRoute.Hard
            : ModelRoute.Normal;

    public static ModelRequest Ask(IReadOnlyList<Fact> facts, ModelRoute route, string? earlierProblem = null) => new(route, Instructions,
        "Facts:\n" + string.Join('\n', facts.Select(f => $"{f.Id}: {f.Text}"))
            + (earlierProblem is null ? string.Empty : $"\n\nYour last answer was not accepted ({earlierProblem}). Follow every rule exactly."),
        "claim_summary", Schema, 2_500); // most of it is for thinking; 1,200 cut off four of thirteen answers in the live test

    /// <summary>Null when the answer does not have the agreed form.</summary>
    public static IReadOnlyList<SummarySentence>? Read(string answer)
    {
        try
        {
            using var parsed = JsonDocument.Parse(answer);
            return [.. parsed.RootElement.GetProperty("sentences").EnumerateArray().Take(SummaryCheck.MostSentences + 1).Select(s => new SummarySentence(
                SummaryCheck.WithoutReferences(s.GetProperty("text").GetString() ?? throw new JsonException("No text.")), [.. s.GetProperty("facts").EnumerateArray().Take(20).Select(f => f.GetString()!)]))];
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or NullReferenceException)
        {
            return null;
        }
    }
}
