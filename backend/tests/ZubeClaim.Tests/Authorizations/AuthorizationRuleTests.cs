using ZubeClaim.Domain;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Settlements;

namespace ZubeClaim.Tests.Authorizations;

/// <summary>The rules without a database: steps, dates and amounts.</summary>
public sealed class AuthorizationRuleTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Day = new(2026, 6, 1);
    private static readonly DateOnly Far = new(2027, 1, 1);

    [Fact]
    public void Only_the_listed_steps_are_possible_and_only_for_the_right_side()
    {
        var allowed = (from f in Enum.GetValues<AuthorizationState>() from t in Enum.GetValues<AuthorizationState>() from p in Enum.GetValues<ClaimParty>()
                       where AuthorizationSteps.IsAllowed(f, t, p) select (f, t, p)).ToList();
        Assert.Equal(18, allowed.Count);
        Assert.DoesNotContain(allowed, s => s.f is AuthorizationState.Refused or AuthorizationState.Cancelled or AuthorizationState.Withdrawn); // the end
        Assert.Equal([AuthorizationState.Approved, AuthorizationState.PartiallyApproved], allowed.Where(s => s.t is AuthorizationState.Withdrawn && s.p is ClaimParty.Reviewer).Select(s => s.f)); // only an approval can be taken back
        Assert.All(allowed.Where(s => s.t is AuthorizationState.Approved or AuthorizationState.PartiallyApproved or AuthorizationState.Refused), s => Assert.Equal(ClaimParty.Reviewer, s.p));
        Assert.All(allowed.Where(s => s.p is ClaimParty.Provider), s => Assert.True(s.t is AuthorizationState.Requested or AuthorizationState.Cancelled));
    }

    [Theory]
    // requested, treatment, late, decided, days, from, until, held
    [InlineData(0, 5, false, 2, 30, 0, 32, 46)]
    [InlineData(0, 0, false, 0, 7, 0, 7, 21)] // treated the same day, before the answer
    [InlineData(0, 25, false, 1, 7, 0, 25, 39)] // the planned day always counts
    [InlineData(0, -10, true, 3, 30, -10, -10, 17)] // a late request is only for its own day, with time to claim after the answer
    public void Dates_follow_the_request_the_treatment_and_the_answer(int requested, int treatment, bool late, int decided, int days, int from, int until, int held) =>
        Assert.Equal(new AuthorizationTerm(Day.AddDays(from), Day.AddDays(until), Day.AddDays(held)),
            AuthorizationTerm.Work(Day.AddDays(requested), Day.AddDays(treatment), late, Day.AddDays(decided), days, Far));

    [Fact]
    public void An_authorization_never_outlives_the_plan()
    {
        Assert.Equal(Day.AddDays(10), AuthorizationTerm.Work(Day, Day.AddDays(5), false, Day, 30, Day.AddDays(10)).ValidUntil);
        Assert.Throws<DomainRuleException>(() => AuthorizationTerm.Work(Day, Day, false, Day, 30, Day.AddDays(-1)));
    }

    [Theory]
    [InlineData(0, null, true)]
    [InlineData(30, null, true)]
    [InlineData(31, null, false)] // further ahead than the insurer authorizes
    [InlineData(-1, null, false)]
    [InlineData(-1, "The eye needed care at once.", true)]
    [InlineData(-14, "The eye needed care at once.", true)]
    [InlineData(-15, "The eye needed care at once.", false)]
    [InlineData(0, "The eye needed care at once.", false)]
    public void Late_requests_need_a_reason_and_have_an_end(int treatment, string? late, bool possible)
    {
        TreatmentAuthorization Ask() => Request(Day.AddDays(treatment), late);
        if (possible)
        {
            Assert.Equal((AuthorizationState.Requested, 1, null), (Ask().State, Ask().Version, Ask().Code));
        }
        else
        {
            Assert.Throws<DomainRuleException>(Ask);
        }
    }

    [Fact]
    public void Codes_are_random_and_only_for_approvals()
    {
        var term = new AuthorizationTerm(Day, Day.AddDays(30), Day.AddDays(44));
        var codes = Enumerable.Range(0, 200).Select(_ =>
        {
            var request = Request(Day);
            request.Take(Guid.NewGuid());
            request.Approve(AuthorizationState.Approved, term);
            Assert.Matches("^DEMO-AUTH-[A-HJ-NP-Z2-9]{10}$", request.Code);
            return request.Code;
        }).ToHashSet();
        Assert.Equal(200, codes.Count);
        Assert.Throws<InvalidOperationException>(() => Request(Day).Approve(AuthorizationState.Refused, term));
        Assert.Throws<ClaimConflictException>(() => Request(Day).Approve(AuthorizationState.Approved, term)); // nobody took it
    }

    [Fact]
    public void A_claim_gets_nothing_without_and_never_more_than_was_agreed()
    {
        var service = new ServiceFacts(true, 20_000m, new MemberShare(10m), 0);
        var none = Allow([Line(1, 20_000m)], service with { AuthorizationMissing = true }).Single();
        Assert.Equal((CoverageReason.AuthorizationMissing, 0m, 0m), (none.Finding, none.Most, none.Suggested));

        var agreed = service with { Authorized = new AuthorizedService(Guid.NewGuid(), 2, 18_000m, 36_000m) };
        Assert.Equal(36_000m, Allow([Line(3, 25_000m)], agreed).Single().Most); // two pieces at the agreed price, not three at the plan's
        var two = Allow([Line(1, 20_000m), Line(2, 20_000m)], agreed, agreed);
        Assert.Equal([(18_000m, 18_000m), (36_000m, 18_000m)], two.Select(l => (l.Most, l.Suggested)));
        var both = Assert.Throws<DomainRuleException>(() => LineAllowance.RequireRoomForAll(two, new Dictionary<Guid, decimal> { [two[0].Line.Id] = 18_000m, [two[1].Line.Id] = 18_000.01m }));
        Assert.Contains("authorized", both.Message, StringComparison.Ordinal);
        LineAllowance.RequireRoomForAll(two, new Dictionary<Guid, decimal> { [two[0].Line.Id] = 18_000m, [two[1].Line.Id] = 18_000m });
        Assert.Equal(5_000m, Allow([Line(1, 20_000m)], agreed with { Authorized = agreed.Authorized! with { Amount = 5_000m } }).Single().Most);
    }

    [Fact]
    public void A_decision_follows_the_amounts_and_large_ones_need_two_people()
    {
        var lines = Allow([Line(2, 20_000m)], new ServiceFacts(true, 20_000m, new MemberShare(10m), 0));
        AuthorizationDecision Make(decimal amount, string? note, decimal limit = 36_000m) => AuthorizationDecision.Make(Guid.NewGuid(), 1, lines,
            new Dictionary<Guid, decimal> { [lines[0].Line.Id] = amount }, note, Guid.NewGuid(), Now, limit).Decision;
        Assert.Equal((AuthorizationState.Approved, 36_000m, false), (Make(40_000m, null).Outcome, Make(40_000m, null).InsurerPays, Make(40_000m, null).NeedsSecondApproval));
        Assert.True(Make(40_000m, null, 35_999.99m).NeedsSecondApproval);
        Assert.Equal(AuthorizationState.PartiallyApproved, Make(20_000m, "Only one lens is needed.").Outcome);
        Assert.Equal(AuthorizationState.Refused, Make(0m, "Not needed now.").Outcome);
        Assert.Throws<DomainRuleException>(() => Make(0m, null));
        Assert.Throws<DomainRuleException>(() => Make(40_000.01m, null));
        var decision = Make(40_000m, null);
        Assert.Throws<DomainRuleException>(() => AuthorizationConfirmation.Create(decision, true, null, decision.DecidedBy, Now));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(91)]
    public void Validity_stays_between_7_and_90_days(int days) => Assert.Throws<DomainRuleException>(() => InsurerSettings.Create(Guid.NewGuid(), authorizationDays: days));

    [Fact]
    public void Only_a_covered_service_can_need_an_authorization()
    {
        var plan = InsurancePlan.Create(Guid.NewGuid(), "Plan", Now);
        var version = PlanVersion.Draft(plan, 1, Day, Far, 1m, Now);
        Assert.Throws<DomainRuleException>(() => PlanService.Create(version, "X1", "Service", false, 1m, 0m, 0, Now, needsAuthorization: true));
        Assert.True(PlanService.Create(version, "X1", "Service", true, 1m, 0m, 0, Now, needsAuthorization: true).NeedsAuthorization);
    }

    private static TreatmentAuthorization Request(DateOnly treatment, string? late = null) => TreatmentAuthorization.Request(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        Guid.NewGuid(), Guid.NewGuid(), treatment, "A fictional reason.", late, 30, Guid.NewGuid(), Now);

    private static ClaimLine Line(int quantity, decimal price) => ClaimLine.Create(Guid.NewGuid(), 1, "LENS", "Lens", quantity, price, Now);

    private static IReadOnlyList<LineAllowance> Allow(ClaimLine[] lines, params ServiceFacts[] services)
    {
        var year = new DatePeriod(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));
        return LineAllowance.WorkAll([.. lines.Zip(services, (l, s) => ((IPricedLine)l, new CoverageFacts(year, new EnrollmentFacts(year, year.StartsOn, year), s)))], Day);
    }
}
