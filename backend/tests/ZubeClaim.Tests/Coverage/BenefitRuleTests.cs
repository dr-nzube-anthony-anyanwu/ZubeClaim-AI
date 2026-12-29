using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Tests.Coverage;

/// <summary>The rules of ADR-033 without a database. The first tests are the examples the owner approved.</summary>
public sealed class BenefitRuleTests
{
    private static readonly DateOnly Date = new(2026, 12, 1);
    private static readonly DatePeriod Year = new(new DateOnly(2026, 1, 1), new DateOnly(2027, 12, 31));
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Example_1_the_price_limit_comes_first()
    {
        var frame = Allow([Line("FRAME", 1, 65_000m)], new ServiceFacts(true, 50_000m, new MemberShare(10m), 0)).Single();
        Assert.Equal((50_000m, 50_000m), (frame.Most, frame.Suggested));
        Assert.Equal((5_000m, 45_000m), Naira.Split(frame.Most, frame.Share));
    }

    [Fact]
    public void Example_2_a_fixed_share_is_paid_once_and_never_more_than_the_amount()
    {
        Assert.Equal((2_000m, 13_000m), Naira.Split(15_000m, new MemberShare(0m, 2_000m)));
        Assert.Equal((2_000m, 43_000m), Naira.Split(3 * 15_000m, new MemberShare(0m, 2_000m)));
        Assert.Equal((1_500m, 0m), Naira.Split(1_500m, new MemberShare(0m, 2_000m)));
    }

    [Fact]
    public void Example_3_only_what_is_left_can_be_allowed()
    {
        var room = new BenefitRoom(Guid.NewGuid(), "Glasses", null, 15_000m);
        var lenses = Allow([Line("LENS", 1, 40_000m)], new ServiceFacts(true, 40_000m, new MemberShare(10m), 0, room)).Single();
        Assert.Equal(16_666.67m, lenses.Most);
        Assert.Equal((1_666.67m, 15_000.00m), Naira.Split(lenses.Most, lenses.Share));
    }

    [Fact]
    public void Used_up_benefit_is_a_clear_no_and_a_partly_used_one_promises_no_share()
    {
        var full = new CoverageFacts(Year, new EnrollmentFacts(Year, Year.StartsOn, Year), new ServiceFacts(true, 40_000m, new MemberShare(10m), 0));
        CoverageDecision With(int? units, decimal? amount) =>
            CoverageEvaluator.Evaluate(full with { Service = full.Service! with { Benefit = new BenefitRoom(Guid.Empty, "", units, amount) } }, Date);

        Assert.Equal(new CoverageDecision(CoverageOutcome.NotCovered, CoverageReason.BenefitUsedUp), With(0, null));
        Assert.Equal(new CoverageDecision(CoverageOutcome.NotCovered, CoverageReason.BenefitUsedUp), With(1, 0m));
        Assert.True(With(1, 35_999.99m).IsPartlyUsed);
        Assert.Equal(4_000m, With(1, 36_000m).MemberShare); // the insurer's part of 40,000 is exactly 36,000
        Assert.Equal(4_000m, With(null, null).MemberShare);
    }

    [Fact]
    public void Plans_without_benefits_calculate_exactly_as_before()
    {
        var random = new Random(33);
        for (var i = 0; i < 20_000; i++)
        {
            decimal price = random.Next(0, 9_000_000) / 100m, asked = random.Next(0, 9_000_000) / 100m, percent = random.Next(0, 10_001) / 100m;
            var quantity = random.Next(1, 6);
            var now = Allow([Line("X", quantity, asked)], new ServiceFacts(true, price, new MemberShare(percent), 0)).Single();

            // The formulas of rule version 2026.1, written out again.
            var most = Math.Min(asked, price) * quantity;
            var member = decimal.Round(most * percent / 100m, 2, MidpointRounding.AwayFromZero);
            Assert.Equal((most, most), (now.Most, now.Suggested));
            Assert.Equal((member, most - member), Naira.Split(now.Most, now.Share));
        }
    }

    [Fact]
    public void Highest_amount_that_fits_is_exact_to_the_kobo()
    {
        var random = new Random(34);
        for (var i = 0; i < 20_000; i++)
        {
            decimal most = random.Next(1, 9_000_000) / 100m, left = random.Next(1, 9_000_000) / 100m;
            var share = i % 4 == 0 ? new MemberShare(0m, random.Next(0, 2_000_000) / 100m) : new MemberShare(random.Next(0, 10_001) / 100m);

            var amount = Naira.MostWithin(most, left, share);

            var (member, insurer) = Naira.Split(amount, share);
            Assert.True(insurer <= left && amount <= most && member + insurer == amount && decimal.Round(amount, 2) == amount, $"{most} {left} {share}");
            Assert.True(amount == most || Naira.Split(amount + 0.01m, share).Insurer > left, $"one kobo more would fit: {most} {left} {share}");
        }

        Assert.Equal(0m, Naira.MostWithin(100m, 0m, new MemberShare(10m)));
        Assert.Equal(100m, Naira.MostWithin(100m, 0m, new MemberShare(100m)));
    }

    [Fact]
    public void Lines_that_share_a_benefit_fit_together_and_money_can_move_between_them()
    {
        var room = new BenefitRoom(Guid.NewGuid(), "Glasses", 3, 50_000m);
        var service = new ServiceFacts(true, 30_000m, new MemberShare(0m), 0, room);
        var lines = Allow([Line("A", 1, 30_000m), Line("B", 1, 30_000m)], service, service);

        Assert.Equal([(30_000m, 30_000m), (30_000m, 20_000m)], lines.Select(l => (l.Most, l.Suggested)));
        Assert.Equal(50_000m, Decide(lines, 30_000m, 20_000m).Allowed);
        Assert.Equal(30_000m, Decide(lines, 0m, 30_000m).Allowed); // the first is refused, so the second may have it all
        Assert.Throws<DomainRuleException>(() => Decide(lines, 30_000m, 20_000.01m));
    }

    [Fact]
    public void Pieces_are_counted_and_a_part_of_a_piece_uses_a_whole_one()
    {
        var room = new BenefitRoom(Guid.NewGuid(), "Lenses", 2, null);
        var service = new ServiceFacts(true, 10_000m, new MemberShare(0m), 0, room);
        var line = Allow([Line("LENS", 4, 12_000m)], service).Single();

        Assert.Equal(20_000m, line.Most); // two of four
        Assert.Equal((0, 1, 1, 2, 2), (line.Units(0m), line.Units(0.01m), line.Units(10_000m), line.Units(10_000.01m), line.Units(20_000m)));
        var two = Allow([Line("LENS", 1, 10_000m), Line("LENS2", 2, 10_000m)], service, service);
        Assert.Equal([10_000m, 10_000m], two.Select(l => l.Suggested));
        Assert.Throws<DomainRuleException>(() => Decide(two, 5_000m, 20_000m)); // half a piece and two more are three
    }

    [Theory]
    [InlineData(null, 24)]
    [InlineData(1, null)]
    [InlineData(0, 24)]
    [InlineData(1, 61)]
    public void Benefit_needs_sensible_rules(int? times, int? months) =>
        Assert.Throws<DomainRuleException>(() => PlanBenefit.Create(Draft(), "FRAMES", "Frames", null, times, months, null, Now));

    [Fact]
    public void Member_pays_a_percentage_or_a_fixed_amount_and_benefits_stay_in_their_plan()
    {
        var version = Draft();
        var other = PlanBenefit.Create(Draft(), "FRAMES", "Frames", 1m, null, null, null, Now);
        Assert.Throws<DomainRuleException>(() => PlanService.Create(version, "X1", "Service", true, 1m, 10m, 0, Now, 5m));
        Assert.Throws<DomainRuleException>(() => PlanService.Create(version, "X1", "Service", true, 1m, 0m, 0, Now, null, ServiceCategory.Frames, other));
        var own = PlanBenefit.Create(version, "FRAMES", "Frames", 1m, null, null, null, Now);
        Assert.Throws<DomainRuleException>(() => PlanService.Create(version, "X1", "Service", false, 1m, 0m, 0, Now, null, ServiceCategory.Frames, own));
        Assert.Throws<DomainRuleException>(() => version.Publish(1, Now, emptyBenefits: 1));
    }

    private static PlanVersion Draft() => PlanVersion.Draft(InsurancePlan.Create(Guid.NewGuid(), "Plan", Now), 1, Year.StartsOn, Year.EndsOn!.Value, 1m, Now);
    private static ClaimLine Line(string code, int quantity, decimal price) => ClaimLine.Create(Guid.NewGuid(), 1, code.PadRight(2, 'X'), "Service", quantity, price, Now);

    private static IReadOnlyList<LineAllowance> Allow(ClaimLine[] lines, params ServiceFacts[] services) =>
        LineAllowance.WorkAll([.. lines.Zip(services, (l, s) => ((IPricedLine)l, new CoverageFacts(Year, new EnrollmentFacts(Year, Year.StartsOn, Year), s)))], Date);

    private static ClaimDecision Decide(IReadOnlyList<LineAllowance> lines, params decimal[] chosen) =>
        ClaimDecision.Make(Guid.NewGuid(), Guid.NewGuid(), 1, lines, lines.Zip(chosen).ToDictionary(p => p.First.Line.Id, p => p.Second),
            DecisionReason.Other, "Reason", Guid.NewGuid(), Now).Decision;
}
