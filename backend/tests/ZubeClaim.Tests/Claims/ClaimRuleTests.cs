using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Tests.Claims;

public sealed class ClaimRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Date = new(2026, 6, 1);
    private static readonly DatePeriod Year = new(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

    [Fact]
    public void Only_the_listed_steps_exist_and_each_has_one_side()
    {
        var states = Enum.GetValues<ClaimState>();
        var allowed = (from a in states from b in states from side in Enum.GetValues<ClaimParty>() where ClaimSteps.IsAllowed(a, b, side) select (a, b)).ToList();
        Assert.Equal(26, allowed.Count);
        Assert.Equal(26, allowed.Distinct().Count()); // no step is open to more than one side
        Assert.DoesNotContain(allowed, step => step.a is ClaimState.Cancelled or ClaimState.Reversed);
        Assert.All(allowed.Where(step => step.b is ClaimState.Settled), step => Assert.Equal(ClaimState.SettlementPending, step.a));
        Assert.False(ClaimSteps.IsAllowed(ClaimState.Draft, ClaimState.Approved, ClaimParty.Reviewer));
    }

    [Fact]
    public void Blueprint_example_adds_up()
    {
        // NGN 20,000 claimed, the plan allows 15,000, the member pays 10% of that.
        var line = ClaimLine.Create(Guid.NewGuid(), 1, "CONSULT", "Consultation", 1, 20_000m, Now);
        var allowance = Allow(line, new ServiceFacts(true, 15_000m, new MemberShare(10m), 0));
        var (decision, _) = Decide([allowance], [15_000m], DecisionReason.PriceAbovePlan, "Above the plan's price.");
        Assert.Equal((ClaimState.PartiallyApproved, 20_000m, 15_000m, 1_500m, 13_500m),
            (decision.Outcome, decision.Submitted, decision.Allowed, decision.MemberPays, decision.InsurerPays));
    }

    [Fact]
    public void Reviewer_cannot_allow_more_than_the_plan_or_the_claim()
    {
        var line = ClaimLine.Create(Guid.NewGuid(), 1, "CONSULT", "Consultation", 2, 10_000m, Now);
        Assert.Equal(20_000m, Allow(line, new ServiceFacts(true, 15_000m, new MemberShare(0m), 0)).Most); // the claim asked for less than the plan's price
        Assert.Equal(0m, Allow(line, null).Most); // not listed in the plan
        Assert.Equal(0m, Allow(line, new ServiceFacts(false, 15_000m, new MemberShare(0m), 0)).Most);
        Assert.Throws<DomainRuleException>(() => Decide([Allow(line, new ServiceFacts(true, 9_000m, new MemberShare(0m), 0))], [18_000.01m], DecisionReason.Other, "Too much."));
        Assert.Throws<DomainRuleException>(() => Decide([Allow(line, null)], [1m], DecisionReason.Other, "Not listed."));
    }

    [Fact]
    public void Less_than_the_full_amount_needs_a_reason_and_an_explanation()
    {
        var allowance = Allow(ClaimLine.Create(Guid.NewGuid(), 1, "CONSULT", "Consultation", 1, 100m, Now), new ServiceFacts(true, 100m, new MemberShare(0m), 0));
        Assert.Equal(ClaimState.Approved, Decide([allowance], [100m], DecisionReason.MeetsPlan, null).Decision.Outcome);
        Assert.Throws<DomainRuleException>(() => Decide([allowance], [0m], DecisionReason.MissingEvidence, null));
        Assert.Throws<DomainRuleException>(() => Decide([allowance], [50m], DecisionReason.MeetsPlan, "A note."));
        Assert.Equal(ClaimState.Denied, Decide([allowance], [0m], DecisionReason.MissingEvidence, "No report attached.").Decision.Outcome);
        Assert.Throws<DomainRuleException>(() => Decide([allowance], [], DecisionReason.MeetsPlan, null)); // a line without an amount
    }

    [Theory]
    [InlineData("../../etc/passwd", "passwd.pdf")]
    [InlineData("C:\\Users\\x\\report.exe", "report.pdf")]
    [InlineData("invoice.pdf.exe", "invoice_pdf.pdf")]
    [InlineData("<script>alert(1)</script>.pdf", "script.pdf")]
    [InlineData("a\r\nSet-Cookie: x=1.pdf", "a__Set-Cookie_ x_1.pdf")]
    [InlineData("...", "document.pdf")]
    [InlineData("", "document.pdf")]
    public void File_names_are_made_safe(string sent, string expected) =>
        Assert.Equal(expected, FileKinds.SafeName(sent, FileKinds.Recognize("%PDF-1.7"u8)!));

    [Fact]
    public void File_type_comes_from_its_first_bytes()
    {
        Assert.Equal("application/pdf", FileKinds.Recognize("%PDF-1.4"u8)?.ContentType);
        Assert.Equal("image/png", FileKinds.Recognize([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1])?.ContentType);
        Assert.Equal("image/jpeg", FileKinds.Recognize([0xFF, 0xD8, 0xFF, 0xE0])?.ContentType);
        Assert.Null(FileKinds.Recognize("MZ program"u8));
        Assert.Null(FileKinds.Recognize("<html><script>"u8));
        Assert.Null(FileKinds.Recognize(" %PDF-1.4"u8));
        Assert.Null(FileKinds.Recognize("PK\u0003\u0004"u8));
        Assert.Null(FileKinds.Recognize([]));
    }

    private static LineAllowance Allow(ClaimLine line, ServiceFacts? service) =>
        LineAllowance.WorkAll([((IPricedLine)line, new CoverageFacts(Year, new EnrollmentFacts(Year, Year.StartsOn, Year), service))], Date).Single();

    private static (ClaimDecision Decision, IReadOnlyList<ClaimDecisionLine> Lines) Decide(
        IReadOnlyList<LineAllowance> allowances, decimal[] chosen, DecisionReason reason, string? note) =>
        ClaimDecision.Make(Guid.NewGuid(), Guid.NewGuid(), 1, allowances,
            allowances.Zip(chosen).ToDictionary(p => p.First.Line.Id, p => p.Second), reason, note, Guid.NewGuid(), Now);
}
