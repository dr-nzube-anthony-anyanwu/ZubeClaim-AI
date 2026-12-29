using ZubeClaim.Domain;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Tests.Coverage;

public sealed class CoverageRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DatePeriod Contract = new(new DateOnly(2026, 1, 1), null);
    private static readonly EnrollmentFacts Enrolled = new(
        new DatePeriod(new DateOnly(2026, 3, 1), new DateOnly(2026, 8, 31)), new DateOnly(2026, 3, 1),
        new DatePeriod(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)));
    private static readonly ServiceFacts Consultation = new(true, 15_000m, new MemberShare(10m), 0);

    [Theory]
    [InlineData("2026-02-28", CoverageOutcome.NotCovered, CoverageReason.NotEnrolledOnDate)] // the day before
    [InlineData("2026-03-01", CoverageOutcome.Covered, CoverageReason.None)] // first day
    [InlineData("2026-08-31", CoverageOutcome.Covered, CoverageReason.None)] // last day
    [InlineData("2026-09-01", CoverageOutcome.NotCovered, CoverageReason.NotEnrolledOnDate)] // the day after
    [InlineData("2025-12-31", CoverageOutcome.NotCovered, CoverageReason.NoContractOnDate)]
    public void Dates_include_the_first_and_last_day(string date, CoverageOutcome outcome, CoverageReason reason)
    {
        var decision = CoverageEvaluator.Evaluate(new CoverageFacts(Contract, Enrolled, Consultation), DateOnly.Parse(date, null));
        Assert.Equal((outcome, reason), (decision.Outcome, decision.Reason));
        Assert.Equal(outcome is CoverageOutcome.Covered, decision.MemberShare is not null);
    }

    [Fact]
    public void Missing_information_is_never_a_yes()
    {
        var date = new DateOnly(2026, 6, 1);
        Assert.Equal(new CoverageDecision(CoverageOutcome.Unknown, CoverageReason.ServiceNotListed),
            CoverageEvaluator.Evaluate(new CoverageFacts(Contract, Enrolled, null), date));
        Assert.Equal(CoverageOutcome.NotCovered, CoverageEvaluator.Evaluate(new CoverageFacts(null, Enrolled, Consultation), date).Outcome);
        Assert.Equal(CoverageOutcome.NotCovered, CoverageEvaluator.Evaluate(new CoverageFacts(Contract, null, Consultation), date).Outcome);
        Assert.Equal(CoverageReason.ServiceNotCovered,
            CoverageEvaluator.Evaluate(new CoverageFacts(Contract, Enrolled, Consultation with { IsCovered = false }), date).Reason);
    }

    [Theory]
    [InlineData("2026-03-30", CoverageOutcome.NotCovered)]
    [InlineData("2026-03-31", CoverageOutcome.Covered)]
    public void Thirty_day_wait_ends_on_the_thirty_first_day(string date, CoverageOutcome expected) =>
        Assert.Equal(expected, CoverageEvaluator.Evaluate(
            new CoverageFacts(Contract, Enrolled, Consultation with { WaitingDays = 30 }), DateOnly.Parse(date, null)).Outcome);

    [Fact]
    public void Blueprint_example_is_exact() => Assert.Equal((1_500.00m, 13_500.00m), Naira.Split(15_000m, new MemberShare(10m)));

    [Fact]
    public void Both_parts_always_add_up_to_the_price()
    {
        foreach (var price in new[] { 0m, 0.01m, 0.05m, 1m, 33.33m, 99.99m, 12_345.67m, 9_999_999.99m })
        {
            for (var percent = 0m; percent <= 100m; percent += 0.37m)
            {
                var (member, insurer) = Naira.Split(price, new MemberShare(percent));
                Assert.Equal(price, member + insurer);
                Assert.True(member >= 0 && insurer >= 0 && decimal.Round(member, 2) == member);
            }
        }
    }

    [Fact]
    public void Published_version_and_impossible_values_are_refused()
    {
        var plan = InsurancePlan.Create(Guid.NewGuid(), "ZC-Fictional Plan", Now);
        var version = PlanVersion.Draft(plan, 1, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), 500_000m, Now);
        Assert.Throws<DomainRuleException>(() => version.Publish(services: 0, Now));
        Assert.Throws<DomainRuleException>(() => Service(version, price: 10.001m));
        Assert.Throws<DomainRuleException>(() => Service(version, price: -1m));
        Assert.Throws<DomainRuleException>(() => Service(version, percent: 100.01m));
        Assert.Throws<DomainRuleException>(() => Enrollment.Create(plan.InsurerId, Guid.NewGuid(), version, version.StartsOn, version.EndsOn, Now));

        version.Publish(services: 1, Now);

        Assert.Throws<DomainRuleException>(() => Service(version));
        Assert.Throws<DomainRuleException>(() => version.Publish(services: 1, Now));
        Assert.Throws<DomainRuleException>(() =>
            Enrollment.Create(plan.InsurerId, Guid.NewGuid(), version, version.StartsOn, version.EndsOn.AddDays(1), Now));
        Assert.Throws<DomainRuleException>(() => DatePeriod.Create(new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void Business_day_follows_nigeria() => Assert.Equal(new DateOnly(2027, 1, 1),
        BusinessCalendar.Today(new DateTimeOffset(2026, 12, 31, 23, 30, 0, TimeSpan.Zero)));

    private static PlanService Service(PlanVersion version, decimal price = 100m, decimal percent = 10m) =>
        PlanService.Create(version, "CONSULT", "Consultation", true, price, percent, 0, Now);
}
