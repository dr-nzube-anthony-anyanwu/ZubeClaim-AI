using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Visits;

namespace ZubeClaim.Tests.Visits;

/// <summary>The estimate without a database (ADR-041, TR-95 and TR-112).</summary>
public sealed class EstimateTests
{
    private static readonly DateOnly Day = new(2026, 6, 1);
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DatePeriod Year = new(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

    private static ClaimLine Line(string code, int quantity, decimal price, int position = 1) => ClaimLine.Create(Guid.Empty, position, code, "Fictional", quantity, price, Now);

    private static CoverageFacts Facts(decimal price, decimal percent, BenefitRoom? room = null, bool missing = false, GlassesPart part = GlassesPart.None, bool covered = true) =>
        new(Year, new EnrollmentFacts(Year, Year.StartsOn, Year), new ServiceFacts(covered, price, new MemberShare(percent), 0, room, AuthorizationMissing: missing, Part: part));

    [Fact]
    public void Estimate_and_claim_agree_in_300_random_cases_and_never_pay_more_than_is_left()
    {
        var random = new Random(41);
        for (var round = 0; round < 300; round++)
        {
            var room = new BenefitRoom(Guid.NewGuid(), "Glasses", null, random.Next(0, 60_000), random.Next(0, 3), random.Next(0, 5));
            var lines = Enumerable.Range(1, random.Next(1, 6)).Select(i =>
            {
                var part = random.Next(4) switch { 0 => GlassesPart.Frame, 1 => GlassesPart.Lens, 2 => GlassesPart.Extra, _ => GlassesPart.None };
                return (Line: (IPricedLine)Line($"S{i}", random.Next(1, 4), random.Next(0, 3_000_000) / 100m, i),
                    Facts: Facts(random.Next(1, 25_000), random.Next(0, 5) * 10, part is GlassesPart.None ? null : room, random.Next(5) == 0, part, random.Next(8) != 0));
            }).ToList();
            var claim = LineAllowance.WorkAll(lines, Day);
            var plenty = Estimate.Work(lines, 10_000_000m, Day);
            Assert.Equal(claim.Select(c => (c.Suggested, Naira.Split(c.Suggested, c.Share).Insurer)), plenty.Select(e => (e.Allowed, e.InsurerPays)));

            var left = (decimal)random.Next(0, 30_000);
            var tight = Estimate.Work(lines, left, Day);
            Assert.True(tight.Sum(e => e.InsurerPays) <= left);
            Assert.All(tight, e =>
            {
                Assert.InRange(e.InsurerPays, 0m, e.Allowed);
                Assert.Equal(e.Line.Amount, e.PatientPays + e.InsurerPays);
                Assert.True(e.Allowed > 0 || e.Line.Amount == 0 || e.Finding is not CoverageReason.None || e.Line.UnitPrice == 0, "Every line without money says why.");
            });
        }
    }

    [Fact]
    public void A_service_without_the_insurers_yes_is_paid_by_the_patient_and_the_better_case_stands_beside_it()
    {
        var both = new[] { ((IPricedLine)Line("LENS", 1, 20_000m), Facts(20_000m, 10, missing: true)), ((IPricedLine)Line("CONSULT", 1, 18_000m, 2), Facts(15_000m, 10)) };
        var now = Estimate.Work(both, 500_000m, Day);
        Assert.Equal([(CoverageReason.AuthorizationMissing, 20_000m, 0m, 18_000m), (CoverageReason.None, 4_500m, 13_500m, 13_500m)], now.Select(e => (e.Finding, e.PatientPays, e.InsurerPays, e.InsurerPaysIfAgreed)));

        // With little left for the year, the first service takes it once it is agreed.
        Assert.Equal([(0m, 15_000m), (13_500m, 0m)], Estimate.Work(both, 15_000m, Day).Select(e => (e.InsurerPays, e.InsurerPaysIfAgreed)));
        Assert.Equal(CoverageReason.YearlyLimitUsedUp, Estimate.Work([both[1]], 0m, Day)[0].Finding);
    }

    [Fact]
    public void A_quotation_ends_after_24_hours_or_with_a_change_and_takes_one_choice()
    {
        Visit Open() => Visit.Open(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Day, Guid.NewGuid(), Now);
        var (visit, me) = (Open(), Guid.NewGuid());
        Assert.Throws<DomainRuleException>(() => Quotation.Make(visit, 0, 0, me, Now));
        var quotation = Quotation.Make(visit, 1, 0, me, Now);
        Assert.True(quotation.IsCurrent(visit, Now.AddHours(24).AddSeconds(-1)));
        Assert.False(quotation.IsCurrent(visit, Now.AddHours(24)));
        Assert.Throws<DomainRuleException>(() => quotation.Choose(2, visit, me, Now)); // there is no second one
        Assert.Throws<DomainRuleException>(() => quotation.Choose(3, visit, me, Now));
        Assert.Throws<ClaimConflictException>(() => quotation.Choose(1, visit, me, Now.AddHours(24)));
        quotation.Choose(1, visit, me, Now);
        Assert.Throws<ClaimConflictException>(() => quotation.Choose(1, visit, me, Now));
        Assert.False(quotation.IsOutdated(visit));
        visit.Describe(null, null);
        Assert.True(quotation.IsOutdated(visit));

        var old = Quotation.Make(visit, 1, 1, me, Now);
        visit.CheckedAgain(Guid.NewGuid());
        Assert.False(old.IsCurrent(visit, Now));
        Assert.Throws<ClaimConflictException>(() => old.Choose(2, visit, me, Now));
    }

    [Fact]
    public void Only_three_findings_stop_a_claim_and_they_did_before() =>
        Assert.Equal([ReadinessKind.NoServices, ReadinessKind.FileNotScanned, ReadinessKind.EyeMissing], Enum.GetValues<ReadinessKind>().Where(k => k.Stops()));
}
