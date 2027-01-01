using Microsoft.EntityFrameworkCore;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.DevTools;

/// <summary>
/// Thirty made-up claims at a separate fictional insurer, so hints can be seen without touching anybody's own test claims.
/// They are written as submitted; the background checks look at them the next time the API runs.
/// </summary>
internal static class DemoClaims
{
    public const string Insurer = "ZC-Fictional Demo Mutual";

    private static readonly (string Code, string Name, decimal Price)[] Services =
        [("CONSULT", "Eye consultation", 15_000m), ("PHYSIO", "Physiotherapy", 11_000m), ("LABTEST", "Laboratory test", 12_500m),
         ("XRAY", "X-ray", 28_000m), ("MINORSURG", "Small operation", 145_000m), ("CATARACT", "Cataract surgery", 270_000m)];

    public static async Task<Organization> SeedAsync(ZubeClaimDbContext database, DateTimeOffset now)
    {
        if (await database.Organizations.SingleOrDefaultAsync(o => o.DisplayName == Insurer) is { } existing)
        {
            return existing;
        }

        var today = BusinessCalendar.Today(now);
        var insurer = Organization.Create(OrganizationType.Insurer, Insurer, now);
        Organization[] clinics = [Organization.Create(OrganizationType.Provider, "ZC-Fictional Demo Clinic North", now), Organization.Create(OrganizationType.Provider, "ZC-Fictional Demo Clinic South", now)];
        var plan = InsurancePlan.Create(insurer.Id, "ZC-Fictional Demo Plan", now);
        var version = PlanVersion.Draft(plan, 1, today.AddDays(-200), today.AddDays(200), 5_000_000m, now);
        database.AddRange(insurer, clinics[0], clinics[1]);
        await database.SaveChangesAsync();
        database.AddRange(plan, version);
        await database.SaveChangesAsync();
        database.AddRange(Services.Select(s => PlanService.Create(version, s.Code, s.Name, true, s.Price, 10m, 0, now)));
        await database.SaveChangesAsync();
        version.Publish(Services.Length, now);
        await database.SaveChangesAsync();
        var members = Enumerable.Range(1, 6).Select(n => InsuredMember.Create(insurer.Id, $"SYN-DEMO-{n:0000}", $"Fictional Demo Member {n}", new DateOnly(1980, n, 10), null, now)).ToList();
        database.AddRange(members);
        await database.SaveChangesAsync();
        var enrollments = members.Select(m => Enrollment.Create(insurer.Id, m.Id, version, today.AddDays(-150), today.AddDays(150), now)).ToList();
        database.AddRange(enrollments);
        database.AddRange(clinics.Select(c => ProviderContract.Create(insurer.Id, c.Id, today.AddDays(-150), null, now)));
        await database.SaveChangesAsync();

        var moment = now;
        foreach (var (member, clinic, daysAgo, code, price) in Claims().OrderByDescending(c => c.DaysAgo))
        {
            moment = moment.AddMilliseconds(50);
            var day = today.AddDays(-daysAgo);
            var service = Services.Single(s => s.Code == code);
            await WriteAsync(database, clinics[clinic].Id, enrollments[member], day, code, service.Name, price ?? service.Price, moment);
        }

        Console.WriteLine($"Thirty demo claims written for {Insurer}");
        return insurer;
    }

    /// <summary>One claim as it looks after the clinic sent it at that moment.</summary>
    internal static async Task WriteAsync(ZubeClaimDbContext database, Guid clinic, Enrollment enrollment, DateOnly day, string code, string name, decimal price, DateTimeOffset moment)
    {
        var check = EligibilityCheck.Record(clinic, enrollment.InsurerId, Guid.Empty, enrollment.Id, day, code, new CoverageDecision(CoverageOutcome.Covered, CoverageReason.None), moment);
        var claim = Claim.Create(clinic, enrollment.InsurerId, enrollment.MemberId, enrollment.Id, check.Id, Guid.NewGuid(), day, Guid.Empty, moment);
        var history = new List<ClaimEvent> { ClaimEvent.Record(claim, null, Guid.Empty, null, moment) };
        history.Add(ClaimEvent.Record(claim, claim.MoveTo(ClaimState.Submitted, ClaimParty.Provider), Guid.Empty, null, moment.AddMilliseconds(1)));
        var revision = ClaimRevision.Create(claim.Id, 1, moment);
        var line = ClaimLine.Create(revision.Id, 1, code, name, 1, price, moment);
        revision.SetContent(null, [line]);

        // One transaction: the background check must never see half a claim.
        await using var transaction = await database.Database.BeginTransactionAsync();
        database.Add(check);
        await database.SaveChangesAsync();
        database.Add(claim);
        await database.SaveChangesAsync();
        database.Add(revision);
        await database.SaveChangesAsync();
        database.Add(line);
        database.AddRange(history);
        await database.SaveChangesAsync();
        revision.Submit(1, Guid.Empty, moment);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private static IEnumerable<(int Member, int Clinic, int DaysAgo, string Code, decimal? Price)> Claims()
    {
        for (var visit = 0; visit < 10; visit++)
        {
            yield return (0, 0, 29 - (3 * visit), "PHYSIO", null); // an honest course of treatment; the last two still get a hint
        }

        yield return (1, 0, 20, "CONSULT", null);
        yield return (1, 0, 20, "CONSULT", null); // the same bill twice
        yield return (2, 0, 18, "XRAY", null);
        yield return (2, 1, 18, "XRAY", null); // the same service elsewhere on that day
        yield return (3, 1, 16, "CONSULT", 27_000m); // 1.8 times the plan's price
        yield return (3, 1, 9, "LABTEST", 31_500m); // 2.5 times
        yield return (4, 0, 12, "MINORSURG", null);
        yield return (4, 0, 9, "MINORSURG", null); // together above the second-approval amount
        yield return (5, 1, 14, "CATARACT", null); // just below that amount
        foreach (var (member, clinic, daysAgo, code) in new[]
        {
            (1, 1, 60, "CONSULT"), (1, 1, 45, "LABTEST"), (2, 0, 70, "CONSULT"), (2, 1, 40, "PHYSIO"), (3, 0, 65, "XRAY"), (3, 0, 50, "CONSULT"),
            (4, 1, 80, "LABTEST"), (4, 1, 48, "CONSULT"), (5, 0, 75, "CONSULT"), (5, 0, 42, "XRAY"), (5, 1, 30, "LABTEST"),
        })
        {
            yield return (member, clinic, daysAgo, code, null);
        }
    }
}
