using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Visits;

namespace ZubeClaim.Tests.Visits;

/// <summary>The visit by itself, without a database (ADR-037).</summary>
public sealed class VisitRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 6, 15);

    private static Visit Open(DateOnly day) => Visit.Open(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), day, Guid.NewGuid(), Now);

    [Fact]
    public void Visit_can_be_used_until_the_fourteenth_day_after_care()
    {
        Assert.Throws<DomainRuleException>(() => Open(Today.AddDays(-15)));
        var visit = Open(Today.AddDays(-14));
        visit.RequireUsable(Now);
        // Midnight in Lagos is 23:00 in UTC.
        visit.RequireUsable(new DateTimeOffset(2026, 6, 15, 22, 59, 59, TimeSpan.Zero));
        Assert.Throws<ClaimConflictException>(() => visit.RequireUsable(new DateTimeOffset(2026, 6, 15, 23, 0, 0, TimeSpan.Zero)));
        Assert.True(Open(Today.AddDays(30)).IsUsable(Now)); // an appointment
    }

    [Fact]
    public void Closed_visit_does_not_change_and_everybody_must_have_seen_the_newest_version()
    {
        var visit = Open(Today);
        visit.RequireVersion(1);
        visit.Close();
        Assert.Throws<ClaimConflictException>(() => visit.RequireVersion(1));
        Assert.Contains("closed", Assert.Throws<ClaimConflictException>(() => visit.RequireUsable(Now)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Referral_is_a_name_and_a_day_or_nothing()
    {
        var visit = Open(Today);
        visit.Describe("  ZC-Fictional Family Clinic ", Today);
        Assert.Equal("Referred by ZC-Fictional Family Clinic on 2026-06-15.", visit.ReferralNote);
        Assert.Throws<DomainRuleException>(() => visit.Describe("ZC-Fictional Clinic", null));
        Assert.Throws<DomainRuleException>(() => visit.Describe(" ", Today));
        Assert.Throws<DomainRuleException>(() => visit.Describe("ZC-Fictional Clinic", Today.AddDays(1)));
        visit.Describe(null, null);
        Assert.Null(visit.ReferralNote);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1001, 1)]
    [InlineData(1, -1)]
    [InlineData(1, 0.001)]
    public void Services_follow_the_rules_of_a_claim(int quantity, double price) =>
        Assert.Throws<DomainRuleException>(() => VisitLine.Create(Guid.NewGuid(), 1, "LENS", "Lens", quantity, (decimal)price, EyeSide.NotStated, Now));
}
