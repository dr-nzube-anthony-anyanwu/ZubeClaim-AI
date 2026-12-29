using ZubeClaim.Domain.Assistants;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Intelligence;
using ZubeClaim.Infrastructure.Assistants;

namespace ZubeClaim.Tests.Assistants;

public sealed class SummaryCheckTests
{
    private static readonly IReadOnlyList<Fact> Facts = FactAssistants.Number(
    [
        (FactKind.Claim, "The claim has 2 services for NGN 35,000.00 in total.", true),
        (FactKind.Eligibility, "CONSULT: 1 at NGN 20,000.00 each. The plan covers it, up to NGN 15,000.00 each.", true),
        (FactKind.Eligibility, "COSMETIC: 1 at NGN 15,000.00 each. The plan does not cover it: the service is excluded.", true),
        (FactKind.Validation, "There is no document.", true),
        (FactKind.Document, "Document 1 matches the claim in everything that was found.", false),
        (FactKind.Risk, "Worth a closer look: it looks like the same bill twice.", true),
        (FactKind.Eligibility, "Unlisted service 1: 1 at NGN 5,000.00 each. The plan does not list it, so it is unknown whether it is covered.", true),
        (FactKind.Document, "Document 2 differs from the claim: member number.", true),
        (FactKind.Document, "Document 2 does not clearly show: clinic.", false),
    ]);

    [Theory]
    [InlineData("Two services were claimed for NGN 35,000.00 in total.", "F1")]
    [InlineData("CONSULT costs NGN 20,000, while the plan covers up to NGN 15,000 each.", "F2")]
    [InlineData("The plan does not cover COSMETIC, and no document was sent.", "F3,F4")]
    [InlineData("This looks like the same bill twice.", "F6")]
    [InlineData("It is unknown whether unlisted service 1 is covered.", "F7")]
    [InlineData("Unlisted service 1 costs NGN 5,000.00 and is not listed, so coverage is unknown.", "F7")] // wrongly rejected in the live test
    [InlineData("Document 2 differs in member number and is unclear on clinic.", "F8,F9")] // the same
    public void Sentence_that_stays_with_its_facts_is_accepted(string text, string ids) => Assert.Null(Check(text, ids));

    [Theory]
    [InlineData("The claim is for NGN 53,000.00.", "F1", "WrongNumber")]
    [InlineData("The claim has three services.", "F1", "WrongNumber")]
    [InlineData("CONSULT costs NGN 20,000.00.", "F1", "WrongNumber")] // true, but not in the fact it names
    [InlineData("The claim has 2 services.", "", "NoSource")]
    [InlineData("The claim has 2 services.", "F99", "NoSource")]
    [InlineData("The claim has 2 services.", "F1,F99", "NoSource")]
    [InlineData("The plan covers COSMETIC.", "F3", "Contradiction")]
    [InlineData("The plan does not cover CONSULT.", "F2", "Contradiction")]
    [InlineData("Document 1 differs from the claim.", "F5", "Contradiction")]
    [InlineData("The document matches the claim.", "F4", "Contradiction")]
    [InlineData("There is no document.", "F5", "Contradiction")]
    [InlineData("Unlisted service 1 is not covered.", "F7", "Contradiction")]
    [InlineData("The plan covers unlisted service 1.", "F7", "Contradiction")]
    [InlineData("Unlisted service 1 is not listed, so coverage is unknown, and CONSULT is not covered.", "F7,F2", "Contradiction")]
    [InlineData("Document 1 is unclear.", "F5", "Contradiction")]
    [InlineData("CONSULT may be a duplicate.", "F2", "Contradiction")]
    [InlineData("This claim should be approved.", "F1", "Judging")]
    [InlineData("I recommend paying CONSULT.", "F2", "Judging")]
    [InlineData("This is fraudulent.", "F6", "Judging")]
    [InlineData("The claim was denied.", "F1", "Judging")]
    [InlineData("See https://example.com for the claim.", "F1", "WrongForm")]
    [InlineData("<b>The claim</b> has 2 services.", "F1", "WrongForm")]
    public void Invented_wrong_or_judging_sentence_rejects_the_answer(string text, string ids, string problem)
    {
        Assert.Equal(problem, Check(text, ids));
        // One bad sentence is enough, even between good ones.
        Assert.Equal(problem, SummaryCheck.FindProblem([Sentence("The claim has 2 services.", "F1"), Sentence(text, ids)], Facts));
    }

    [Fact]
    public void Nothing_important_can_be_left_out()
    {
        var complete = SummaryCheck.Complete([Sentence("The claim has 2 services.", "F1")], Facts);
        Assert.Equal(["F1", "F2", "F3", "F4", "F6", "F7", "F8"], complete.SelectMany(s => s.Facts));
        Assert.All(complete.Skip(1), s => Assert.True(s.AddedByRules));
        Assert.Equal("WrongLength", SummaryCheck.FindProblem([], Facts));
        Assert.Equal("WrongLength", SummaryCheck.FindProblem([.. Enumerable.Repeat(Sentence("The claim has 2 services.", "F1"), 9)], Facts));
    }

    [Fact]
    public void Built_in_summary_passes_its_own_check_for_every_kind_of_claim()
    {
        foreach (var example in SummaryExamples.Make(60))
        {
            var facts = FactAssistants.Number(SummaryExamples.Look(example));
            foreach (var sentence in SummaryCheck.BuiltIn(facts))
            {
                Assert.True(SummaryCheck.FindProblem([sentence], facts) is null, sentence.Text);
            }
        }
    }

    [Fact]
    public void Problems_come_before_the_plan_and_the_money()
    {
        var order = SummaryCheck.BuiltIn(Facts).SelectMany(s => s.Facts).ToList();
        Assert.Equal(["F1", "F4", "F6", "F8", "F2", "F3", "F7"], order);
    }

    [Fact]
    public void Repeated_ids_are_removed_from_the_text()
    {
        Assert.Equal("The claim has 2 services.", SummaryCheck.WithoutReferences("The claim has 2 services. [F1][F2]"));
        Assert.Equal("No document, 2 services.", SummaryCheck.WithoutReferences("No document (F4), 2 services [F1, F2]."));
    }

    [Fact]
    public void Harder_claims_get_the_stronger_model()
    {
        Assert.Equal(Application.Assistants.ModelRoute.Normal, SummaryPrompt.Choose(FactAssistants.Number([(FactKind.Claim, "One service.", true)])));
        Assert.Equal(Application.Assistants.ModelRoute.Hard, SummaryPrompt.Choose(FactAssistants.Number([.. Enumerable.Repeat((FactKind.Document, "Document 1 differs.", true), 3)])));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"sentences":"all fine"}""")]
    [InlineData("""{"sentences":[{"text":null,"facts":["F1"]}]}""")]
    [InlineData("""{"sentences":[{"text":"The claim has 2 services."}]}""")]
    public void Answer_in_another_form_is_not_read(string answer) => Assert.Null(SummaryPrompt.Read(answer));

    private static string? Check(string text, string ids) => SummaryCheck.FindProblem([Sentence(text, ids)], Facts);
    private static SummarySentence Sentence(string text, string ids) => new(text, ids.Split(',', StringSplitOptions.RemoveEmptyEntries));
}
