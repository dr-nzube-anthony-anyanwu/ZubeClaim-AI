using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Intelligence;

namespace ZubeClaim.Tests.Coverage;

/// <summary>Pairs of glasses, larger limits, eyes and renewals, without a database (ADR-036).</summary>
public sealed class OpticalRuleTests
{
    private static readonly DateOnly Date = new(2026, 6, 1);
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DatePeriod Year = new(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
    private const decimal Plenty = 1_000_000m;

    [Theory]
    // items, frames left, lenses left => funded pieces, line by line
    [InlineData("F1 L2", 1, 2, "1 2")] // one pair
    [InlineData("F2 L4", 1, 2, "1 2")] // two pairs on one claim are not one use
    [InlineData("F5 L10", 1, 2, "1 2")]
    [InlineData("F2 L4", 2, 4, "2 4")] // distance and reading glasses, when the plan gives two pairs
    [InlineData("L2", 1, 2, "2")] // the patient brings an own frame
    [InlineData("F1", 1, 2, "1")] // only the frame is replaced
    [InlineData("L1", 1, 2, "1")] // one lens is replaced
    [InlineData("L1 P1", 1, 2, "1 1")] // two different lens types
    [InlineData("L2 P2", 1, 2, "2 0")]
    [InlineData("C1", 1, 2, "1")] // complete glasses
    [InlineData("C1", 1, 1, "0")] // one lens was replaced before, so a complete pair does not fit
    [InlineData("C1 F1 L2", 1, 2, "1 0 0")] // complete glasses and their parts
    [InlineData("C1 L2", 2, 4, "1 2")]
    [InlineData("F1 L2 X2", 1, 2, "1 2 2")] // coatings use no part of a pair
    [InlineData("X2 L2", 1, 2, "2 2")] // the order on the claim does not matter for an extra
    [InlineData("F1 X1", 1, 2, "1 0")] // no lens, no coating
    [InlineData("L1 X1", 1, 0, "0 0")] // the lens is not paid, so its coating is not either
    public void Pairs_are_counted_by_their_parts(string items, int frames, int lenses, string expected)
    {
        var lines = Work(items, new BenefitRoom(Guid.NewGuid(), "Glasses", null, Plenty, frames, lenses));
        Assert.Equal(expected, string.Join(' ', lines.Select(l => l.Units(l.Suggested))));
        LineAllowance.RequireRoomForAll(lines, lines.ToDictionary(l => l.Line.Id, l => l.Suggested)); // what is suggested always fits
    }

    [Fact]
    public void Money_goes_in_the_order_of_the_claim_with_extras_last_and_unpaid_pieces_use_nothing()
    {
        // 25,000 for a frame of 20,000, two lenses of 9,000 and a coating of 3,000.
        var lines = Work("X1 F1 L2", Room(25_000m));
        Assert.Equal([0m, 20_000m, 5_000m], lines.Select(l => l.Suggested));
        Assert.Equal([0, 1, 1], lines.Select(l => l.Units(l.Suggested))); // the first lens is partly paid and used, the second is the patient's own

        // The reviewer may move the money, but not beyond the limit, and an extra still needs a lens.
        LineAllowance.RequireRoomForAll(lines, Choose(lines, 0m, 7_000m, 18_000m));
        Assert.Throws<DomainRuleException>(() => LineAllowance.RequireRoomForAll(lines, Choose(lines, 0m, 7_000.01m, 18_000m)));
        Assert.Contains("only together with a lens", Assert.Throws<DomainRuleException>(() => LineAllowance.RequireRoomForAll(lines, Choose(lines, 3_000m, 20_000m, 0m))).Message, StringComparison.Ordinal);

        // A share of 100%: the insurer pays nothing, so nothing of the pair is used. An old kind of benefit keeps its rule.
        var own = Work("F1", Room(25_000m), new MemberShare(100m)).Single();
        Assert.Equal((20_000m, 0, 1), (own.Suggested, own.Units(own.Suggested), own.Pieces(own.Suggested)));
        var old = Work("F1", new BenefitRoom(Guid.NewGuid(), "Frames", 1, null), new MemberShare(100m)).Single();
        Assert.Equal(1, old.Units(old.Suggested));
    }

    [Fact]
    public void The_smallest_rest_of_benefit_and_larger_limit_decides()
    {
        var above = new LargerRoom(Guid.NewGuid(), "Eye care", 15_000m);
        var glasses = new BenefitRoom(Guid.NewGuid(), "Glasses", null, 5_000m, 1, 2, above);
        var tests = new BenefitRoom(Guid.NewGuid(), "Eye tests", 2, 12_000m, Larger: above);
        var direct = new BenefitRoom(above.Id, "Eye care", null, 15_000m);
        var lines = LineAllowance.WorkAll([Line("F1", glasses), Line("L1", glasses), Line("T1", tests), Line("T1", direct)], Date);
        Assert.Equal([5_000m, 0m, 10_000m, 0m], lines.Select(l => l.Suggested)); // 5,000 of glasses, then what is left of 15,000
        Assert.Equal([5_000m, 5_000m, 12_000m, 12_000m], lines.Select(l => l.Most)); // each line alone

        LineAllowance.RequireRoomForAll(lines, Choose(lines, 5_000m, 0m, 5_000m, 5_000m));
        foreach (var tooMuch in new decimal[][] { [5_000m, 0m, 5_000m, 5_000.01m], [2_500m, 2_500.01m, 0m, 0m], [0m, 0m, 12_000m, 3_000.01m] })
        {
            Assert.Throws<DomainRuleException>(() => LineAllowance.RequireRoomForAll(lines, Choose(lines, tooMuch)));
        }
    }

    [Theory]
    [InlineData("33.33", 10_000)]
    [InlineData("10", 4_999.99)]
    [InlineData("0", 0.01)]
    [InlineData("99.99", 1)]
    public void Shares_and_limits_are_exact_to_the_kobo(string percent, double left)
    {
        var share = new MemberShare(decimal.Parse(percent, System.Globalization.CultureInfo.InvariantCulture));
        var line = Work("F1", Room((decimal)left), share).Single();
        var (member, insurer) = Naira.Split(line.Suggested, share);
        Assert.True(insurer <= (decimal)left && member + insurer == line.Suggested);
        Assert.True(line.Suggested == 20_000m || Naira.Split(line.Suggested + 0.01m, share).Insurer > (decimal)left, "one more kobo would have fitted");
    }

    [Theory]
    [InlineData(EyeSide.Right, EyeSide.Left, false)]
    [InlineData(EyeSide.Right, EyeSide.Right, true)]
    [InlineData(EyeSide.Both, EyeSide.Left, true)]
    [InlineData(EyeSide.NotStated, EyeSide.Left, true)]
    [InlineData(EyeSide.NotApplicable, EyeSide.NotApplicable, true)]
    public void Only_right_and_left_certainly_differ(EyeSide one, EyeSide other, bool overlaps) =>
        Assert.Equal((overlaps, overlaps), (one.Overlaps(other), other.Overlaps(one)));

    [Fact]
    public void The_eye_changes_no_amount_and_a_repeated_line_is_refused()
    {
        var room = Room(Plenty) with { LensesLeft = 1 };
        foreach (var eye in Enum.GetValues<EyeSide>())
        {
            Assert.Equal(9_000m, LineAllowance.WorkAll([Line("L2", room, eye: eye)], Date).Single().Suggested);
        }

        ClaimLine With(EyeSide eye) => ClaimLine.Create(Guid.NewGuid(), 1, "OCT", "Scan", 1, 1m, Now, eye);
        Eyes.RequireOneLineEach([With(EyeSide.Right), With(EyeSide.Left), With(EyeSide.Both), With(EyeSide.NotStated), With(EyeSide.NotStated)]);
        Assert.Throws<DomainRuleException>(() => Eyes.RequireOneLineEach([With(EyeSide.Right), With(EyeSide.Right)]));
    }

    [Fact]
    public void Possible_overlaps_ask_a_person_and_do_not_accuse()
    {
        HintClaim Claim(params HintItem[] items) => new(Guid.NewGuid(), "Clinic", Date, 1m, items);
        HintItem Scan(EyeSide eye) => new("OCT", 1, 1m, 1m, eye);
        HintItem Part(string code, GlassesPart part) => new(code, 1, 1m, 1m, Part: part);
        IEnumerable<HintKind> Kinds(HintClaim claim, params HintClaim[] earlier) => HintRules.Find(claim, earlier, 250_000m).Select(h => h.Kind);

        Assert.Equal([HintKind.MayOverlap], Kinds(Claim(Scan(EyeSide.Both), Scan(EyeSide.Right))));
        Assert.Empty(Kinds(Claim(Scan(EyeSide.Left), Scan(EyeSide.Right))));
        Assert.Empty(Kinds(Claim(Scan(EyeSide.Left)), Claim(Scan(EyeSide.Right))));
        Assert.Contains(HintKind.SameBillTwice, Kinds(Claim(Scan(EyeSide.Left)), Claim(Scan(EyeSide.Both))));
        Assert.Equal([HintKind.MayOverlap], Kinds(Claim(Part("SPECS", GlassesPart.CompleteGlasses), Part("FRAME", GlassesPart.Frame))));
        Assert.Contains(HintKind.MayOverlap, Kinds(Claim(Part("FRAME", GlassesPart.Frame)), Claim(Part("SPECS", GlassesPart.CompleteGlasses))));
        Assert.Empty(Kinds(Claim(Part("FRAME", GlassesPart.Frame), Part("LENS", GlassesPart.Lens))));
    }

    [Fact]
    public void Rules_that_make_no_sense_are_refused()
    {
        var (version, _) = Plan(1, Year.StartsOn);
        var (other, _) = Plan(2, Year.StartsOn.AddYears(1));
        PlanBenefit Add(BenefitRules rules, decimal? money = 1m, int? times = 1, PlanVersion? to = null) =>
            PlanBenefit.Create(to ?? version, "B1", "Benefit", money, times, times is null ? null : 24, null, Now, rules);
        var larger = Add(new BenefitRules(IsLarger: true), times: null);
        foreach (var wrong in new Func<PlanBenefit>[]
        {
            () => Add(new BenefitRules(MoneyMonths: 24), money: null), () => Add(new BenefitRules(MoneyMonths: 61)), () => Add(new BenefitRules(BenefitCounting.Pairs), times: null),
            () => Add(new BenefitRules(IsLarger: true)), () => Add(new BenefitRules(IsLarger: true), money: null, times: null),
            () => Add(new BenefitRules(IsLarger: true, Larger: larger), times: null), // only one level
            () => Add(new BenefitRules(Larger: Add(new BenefitRules()))), () => Add(new BenefitRules(Larger: larger), to: other), () => Add(new BenefitRules(ContinuesEarlierUse: true)),
        })
        {
            Assert.Throws<DomainRuleException>(() => wrong());
        }

        var pairs = Add(new BenefitRules(BenefitCounting.Pairs, Larger: larger));
        Assert.Throws<DomainRuleException>(() => PlanService.Create(version, "X1", "Service", true, 1m, 0m, 0, Now, benefit: pairs)); // what is it: a frame or a lens?
        Assert.Equal(GlassesPart.Lens, PlanService.Create(version, "X1", "Service", true, 1m, 0m, 0, Now, benefit: pairs, part: GlassesPart.Lens).Part);
        Assert.Equal(version.StartsOn, larger.CountsFrom);
        Assert.Equal(version.StartsOn, larger.CopyTo(other, null, Now).CountsFrom); // a copy continues, it does not start again
    }

    [Fact]
    public void A_new_name_or_grouping_never_forgets_earlier_use_by_accident()
    {
        var (first, next) = (Plan(1, Year.StartsOn).Version, Plan(2, Year.StartsOn.AddYears(1)).Version);
        PlanBenefit B(PlanVersion v, string code, BenefitRules? rules = null) => PlanBenefit.Create(v, code, code, 10m, rules?.IsLarger is true ? null : 1, rules?.IsLarger is true ? null : 24, null, Now, rules);
        PlanService S(PlanVersion v, string code, PlanBenefit? b) => PlanService.Create(v, code, code, true, 1m, 0m, 0, Now, benefit: b);
        var glasses = B(first, "GLASSES");
        var before = new[] { S(first, "FRAME", glasses) };
        IReadOnlyList<string> Forgotten(PlanBenefit[] now, PlanService[] services) => RenewalCheck.Forgotten([glasses], before, now, services);

        var same = B(next, "GLASSES");
        Assert.Empty(Forgotten([same], [S(next, "FRAME", same)]));
        var renamed = B(next, "OPTICAL");
        Assert.Equal(2, Forgotten([renamed], [S(next, "FRAME", renamed)]).Count);
        var continued = B(next, "OPTICAL", new BenefitRules(Continues: ["GLASSES"]));
        Assert.Empty(Forgotten([continued], [S(next, "FRAME", continued)]));
        Assert.Single(Forgotten([same], [S(next, "FRAME", null)])); // the service left its benefit
        var frames = B(next, "FRAMES");
        Assert.Contains(Forgotten([same, frames], [S(next, "LENS", same), S(next, "FRAME", frames)]), m => m.Contains("FRAME would leave", StringComparison.Ordinal));

        var larger = B(next, "GLASSES", new BenefitRules(IsLarger: true)); // the same name, now a new larger limit
        Assert.Contains(Forgotten([larger], [S(next, "FRAME", larger)]), m => m.Contains("start again", StringComparison.Ordinal));
        Assert.Empty(Forgotten([B(next, "GLASSES", new BenefitRules(IsLarger: true, ContinuesEarlierUse: true))], []));

        // Two renewals later the first name must still be known.
        var old = B(first, "OPTICAL", new BenefitRules(Continues: ["GLASSES"]));
        Assert.Contains(RenewalCheck.Forgotten([old], [], [B(next, "OPTICAL")], []), m => m.Contains("would forget", StringComparison.Ordinal));
    }

    [Theory] // the plan "Clear Sight" of the demo data: 60,000 for glasses, one pair
    [InlineData("FRAME:1:20000 LENS:2:9000 COATING:2:4000", 1, 2, "20000 18000 8000")]
    [InlineData("LENS:1:9000 LENS:1:9000", 1, 2, "9000 9000")]
    [InlineData("FRAME:2:20000 LENS:4:9000", 1, 2, "20000 18000")]
    [InlineData("LENS:1:9000 LENS:1:16000", 1, 2, "9000 16000")]
    [InlineData("SPECS:1:38000 FRAME:1:20000", 1, 2, "38000 0")]
    [InlineData("FRAME:1:20000 LENS:2:16000 COATING:3:4000", 1, 2, "20000 32000 8000")]
    [InlineData("COATING:1:4000", 1, 2, "0")]
    [InlineData("FRAME:1:20000 LENS:2:9000", 1, 1, "20000 9000")]
    public void Examples_in_START_HERE_are_right(string items, int frames, int lenses, string expected)
    {
        var room = new BenefitRoom(Guid.NewGuid(), "Glasses", null, 60_000m, frames, lenses, new LargerRoom(Guid.NewGuid(), "All eye care", 150_000m));
        var lines = LineAllowance.WorkAll([.. items.Split(' ').Select(i => i.Split(':')).Select(i => Priced(i[0] switch
        {
            "FRAME" => GlassesPart.Frame, "LENS" => GlassesPart.Lens, "SPECS" => GlassesPart.CompleteGlasses, _ => GlassesPart.Extra,
        }, int.Parse(i[1], System.Globalization.CultureInfo.InvariantCulture), int.Parse(i[2], System.Globalization.CultureInfo.InvariantCulture), room))], Date);
        Assert.Equal(expected, string.Join(' ', lines.Select(l => l.Suggested.ToString("0", System.Globalization.CultureInfo.InvariantCulture))));
    }

    private static (PlanVersion Version, InsurancePlan Plan) Plan(int number, DateOnly from)
    {
        var plan = InsurancePlan.Create(Guid.NewGuid(), "Plan", Now);
        return (PlanVersion.Draft(plan, number, from, from.AddYears(1).AddDays(-1), 1m, Now), plan);
    }

    private static BenefitRoom Room(decimal money) => new(Guid.NewGuid(), "Glasses", null, money, 1, 2);

    private static Dictionary<Guid, decimal> Choose(IReadOnlyList<LineAllowance> lines, params decimal[] amounts) => lines.Zip(amounts).ToDictionary(p => p.First.Line.Id, p => p.Second);

    private static IReadOnlyList<LineAllowance> Work(string items, BenefitRoom room, MemberShare share = default) =>
        LineAllowance.WorkAll([.. items.Split(' ').Select(i => Line(i, room, share))], Date);

    private static (IPricedLine, CoverageFacts) Line(string item, BenefitRoom room, MemberShare share = default, EyeSide eye = EyeSide.NotStated)
    {
        var (part, price) = item[0] switch
        {
            'F' => (GlassesPart.Frame, 20_000m), 'L' => (GlassesPart.Lens, 9_000m), 'P' => (GlassesPart.Lens, 18_000m), 'C' => (GlassesPart.CompleteGlasses, 30_000m),
            'X' => (GlassesPart.Extra, 3_000m), _ => (GlassesPart.None, 12_000m),
        };
        var quantity = int.Parse(item[1..], System.Globalization.CultureInfo.InvariantCulture);
        return Priced(part, quantity, price, room, share, eye);
    }

    private static (IPricedLine, CoverageFacts) Priced(GlassesPart part, int quantity, decimal price, BenefitRoom room, MemberShare share = default, EyeSide eye = EyeSide.NotStated) =>
        (ClaimLine.Create(Guid.NewGuid(), 1, $"S-{part}".ToUpperInvariant(), "Fictional", quantity, price, Now, eye),
            new CoverageFacts(Year, new EnrollmentFacts(Year, Year.StartsOn, Year), new ServiceFacts(true, price, share, 0, room, Part: part)));
}
