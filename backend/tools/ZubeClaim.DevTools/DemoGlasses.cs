using Microsoft.EntityFrameworkCore;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.DevTools;

/// <summary>
/// A made-up plan that counts pairs of glasses across a renewal, with three made-up patients: nothing used yet,
/// a pair bought under last year's version, and one lens already replaced. The values belong to no real HMO.
/// </summary>
internal static class DemoGlasses
{
    private const string PlanName = "ZC-Fictional Clear Sight";
    private static readonly string[] Numbers = ["SYN-GLASS-0001", "SYN-GLASS-0002", "SYN-GLASS-0003"];
    private static readonly string[] Names = ["Fictional Glasses New", "Fictional Glasses Used", "Fictional Glasses Lens"];

    public static async Task SeedAsync(ZubeClaimDbContext database, DateTimeOffset now)
    {
        var insurer = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Health Plan");
        var clinic = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Eye Clinic");
        if (await database.Plans.AnyAsync(p => p.InsurerId == insurer.Id && p.Name == PlanName))
        {
            return;
        }

        if (await database.InsuredMembers.AnyAsync(m => m.InsurerId == insurer.Id && Numbers.Contains(m.MemberNumber)))
        {
            Console.WriteLine("The glasses example was left out, because one of its member numbers already exists.");
            return;
        }

        // All or nothing: half an example would be worse than none.
        await using var transaction = await database.Database.BeginTransactionAsync();
        var today = BusinessCalendar.Today(now);
        var plan = InsurancePlan.Create(insurer.Id, PlanName, now);
        database.Add(plan);
        await database.SaveChangesAsync();
        var last = await PublishAsync(database, plan, 1, today.AddDays(-425), today.AddDays(-61), null, now);
        var current = await PublishAsync(database, plan, 2, today.AddDays(-60), today.AddDays(305), last, now);

        var members = Numbers.Select((n, i) => InsuredMember.Create(insurer.Id, n, Names[i], new DateOnly(1988, i + 1, 20), null, now)).ToList();
        database.AddRange(members);
        await database.SaveChangesAsync();
        var before = members.Select(m => Enrollment.Create(insurer.Id, m.Id, last, last.StartsOn, last.EndsOn, now)).ToList();
        var after = members.Select(m => Enrollment.Create(insurer.Id, m.Id, current, current.StartsOn, current.EndsOn, now)).ToList();
        database.AddRange([.. before, .. after]);
        await database.SaveChangesAsync();

        await PaidBeforeAsync(database, clinic.Id, before[1], today.AddDays(-120), now,
            ("FRAME", "Spectacle frame", 20_000m, EyeSide.NotStated, GlassesPart.Frame), ("LENS-SV", "Single vision lens", 9_000m, EyeSide.Right, GlassesPart.Lens),
            ("LENS-SV", "Single vision lens", 9_000m, EyeSide.Left, GlassesPart.Lens));
        await PaidBeforeAsync(database, clinic.Id, after[2], today.AddDays(-10), now, ("LENS-SV", "Single vision lens", 9_000m, EyeSide.Right, GlassesPart.Lens));
        await transaction.CommitAsync();
        Console.WriteLine($"Try glasses with members {string.Join(", ", members.Select(m => $"{m.MemberNumber} (born {m.DateOfBirth:yyyy-MM-dd})"))}, service FRAME.");
    }

    private static async Task<PlanVersion> PublishAsync(ZubeClaimDbContext database, InsurancePlan plan, int number, DateOnly from, DateOnly to, PlanVersion? renewed, DateTimeOffset now)
    {
        var version = PlanVersion.Draft(plan, number, from, to, 500_000m, now);
        // A renewal continues the larger limit, so earlier care still counts.
        var eyeCare = PlanBenefit.Create(version, "EYE-CARE", "All eye care", 150_000m, null, null, null, now, new BenefitRules(IsLarger: true, ContinuesEarlierUse: renewed is not null, MoneyMonths: 24));
        var glasses = PlanBenefit.Create(version, "GLASSES", "Glasses", 60_000m, 1, 24, "Sunglasses", now, new BenefitRules(BenefitCounting.Pairs, 24, eyeCare));
        var tests = PlanBenefit.Create(version, "EYE-TESTS", "Eye tests", null, 2, 12, null, now, new BenefitRules(Larger: eyeCare));
        database.Add(version);
        await database.SaveChangesAsync();
        database.Add(eyeCare);
        await database.SaveChangesAsync();
        database.AddRange(glasses, tests);
        await database.SaveChangesAsync();
        PlanService Service(string code, string text, decimal price, ServiceCategory category, PlanBenefit benefit, GlassesPart part = GlassesPart.None, bool asksEye = false, bool asksFirst = false) =>
            PlanService.Create(version, code, text, true, price, 0m, 0, now, null, category, benefit, asksFirst, part, asksEye);
        PlanService[] services =
        [
            Service("REFRACT", "Eye test for glasses", 9_000m, ServiceCategory.Refraction, tests),
            Service("FRAME", "Spectacle frame", 20_000m, ServiceCategory.Frames, glasses, GlassesPart.Frame),
            Service("LENS-SV", "Single vision lens", 9_000m, ServiceCategory.Lenses, glasses, GlassesPart.Lens, asksEye: true),
            Service("LENS-BIF", "Bifocal lens", 16_000m, ServiceCategory.Lenses, glasses, GlassesPart.Lens, asksEye: true),
            Service("SPECS", "Complete glasses", 38_000m, ServiceCategory.Frames, glasses, GlassesPart.CompleteGlasses),
            Service("COATING", "Anti-glare coating", 4_000m, ServiceCategory.Lenses, glasses, GlassesPart.Extra),
            Service("LENS-SPEC", "Special lens", 25_000m, ServiceCategory.Lenses, glasses, GlassesPart.Lens, asksEye: true, asksFirst: true),
            Service("OCT", "OCT scan", 12_000m, ServiceCategory.Investigation, eyeCare, asksEye: true),
        ];
        database.AddRange(services);
        await database.SaveChangesAsync();
        version.Publish(services.Length, now);
        await database.SaveChangesAsync();
        return version;
    }

    /// <summary>A claim that was sent and approved in full. The database itself writes down what it used.</summary>
    private static async Task PaidBeforeAsync(ZubeClaimDbContext database, Guid clinicId, Enrollment enrollment, DateOnly day, DateTimeOffset now,
        params (string Code, string Name, decimal Price, EyeSide Eye, GlassesPart Part)[] items)
    {
        var insurerId = enrollment.InsurerId;
        var check = EligibilityCheck.Record(clinicId, insurerId, Guid.Empty, enrollment.Id, day, items[0].Code, new CoverageDecision(CoverageOutcome.Covered, CoverageReason.None), now);
        var claim = Claim.Create(clinicId, insurerId, enrollment.MemberId, enrollment.Id, check.Id, Guid.NewGuid(), day, Guid.Empty, now);
        var history = new List<ClaimEvent> { ClaimEvent.Record(claim, null, Guid.Empty, null, now) };
        void Step(ClaimState next, ClaimParty by) => history.Add(ClaimEvent.Record(claim, claim.MoveTo(next, by), Guid.Empty, null, now.AddMilliseconds(history.Count)));
        var revision = ClaimRevision.Create(claim.Id, 1, now);
        var lines = items.Select((item, i) => ClaimLine.Create(revision.Id, i + 1, item.Code, item.Name, 1, item.Price, now, item.Eye)).ToList();
        revision.SetContent(null, lines);
        // Like the other demo claims, it is written with its steps already done; people take these steps through the website.
        Step(ClaimState.Submitted, ClaimParty.Provider);
        Step(ClaimState.UnderReview, ClaimParty.Reviewer);
        Step(ClaimState.Approved, ClaimParty.Reviewer);
        database.Add(check);
        await database.SaveChangesAsync();
        database.Add(claim);
        await database.SaveChangesAsync();
        database.Add(revision);
        await database.SaveChangesAsync();
        database.AddRange(lines);
        await database.SaveChangesAsync();
        revision.Submit(1, Guid.Empty, now);
        await database.SaveChangesAsync();

        var always = new DatePeriod(enrollment.StartsOn, enrollment.EndsOn);
        var allowances = LineAllowance.WorkAll([.. lines.Select((line, i) => ((IPricedLine)line, new CoverageFacts(always, new EnrollmentFacts(always, enrollment.StartsOn, always),
            new ServiceFacts(true, items[i].Price, new MemberShare(0m), 0, Part: items[i].Part))))], day);
        var (decision, decided) = ClaimDecision.Make(claim.Id, revision.Id, 1, allowances, lines.ToDictionary(l => l.Id, l => l.Amount), DecisionReason.MeetsPlan, null, Guid.Empty, now);
        database.Add(decision);
        await database.SaveChangesAsync();
        database.AddRange(decided);
        await database.SaveChangesAsync();
        database.Add(BenefitReservation.Create(claim, enrollment.PlanVersionId, decision, now));
        database.AddRange(history);
        await database.SaveChangesAsync();
    }
}
