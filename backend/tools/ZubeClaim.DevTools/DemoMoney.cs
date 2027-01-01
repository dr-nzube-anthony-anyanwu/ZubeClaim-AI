using Microsoft.EntityFrameworkCore;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.DevTools;

/// <summary>Three made-up claims of different ages, so that the page about money shows something. Nothing is decided or paid.</summary>
internal static class DemoMoney
{
    private const string Number = "SYN-MONEY-0001";

    public static async Task SeedAsync(ZubeClaimDbContext database, DateTimeOffset now)
    {
        var insurer = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Health Plan");
        var clinic = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Eye Clinic");
        if (await database.InsuredMembers.AnyAsync(m => m.InsurerId == insurer.Id && m.MemberNumber == Number))
        {
            return;
        }

        var (today, oldest) = (BusinessCalendar.Today(now), BusinessCalendar.Today(now).AddDays(-100));
        var version = await (from v in database.PlanVersions
                             join p in database.Plans on v.PlanId equals p.Id
                             where p.InsurerId == insurer.Id && p.Name == "ZC-Fictional Silver" && v.PublishedAt != null && v.StartsOn <= oldest && v.EndsOn >= today
                             select v).FirstOrDefaultAsync();
        if (version is null || !await database.Contracts.AnyAsync(c => c.InsurerId == insurer.Id && c.ProviderId == clinic.Id && c.StartsOn <= oldest))
        {
            Console.WriteLine("The example about money was left out, because its plan or contract is not valid for it today.");
            return;
        }

        var member = InsuredMember.Create(insurer.Id, Number, "Fictional Money Patient", new DateOnly(1977, 2, 9), null, now);
        database.Add(member);
        await database.SaveChangesAsync();
        var enrollment = Enrollment.Create(insurer.Id, member.Id, version, version.StartsOn, version.EndsOn, now);
        database.Add(enrollment);
        await database.SaveChangesAsync();
        foreach (var daysAgo in new[] { 100, 45, 20 })
        {
            await DemoClaims.WriteAsync(database, clinic.Id, enrollment, today.AddDays(-daysAgo), "CONSULT", "Eye consultation", 15_000m, now.AddDays(-daysAgo));
        }

        Console.WriteLine($"Try the page Money with member {Number}: three claims, sent 100, 45 and 20 days ago.");
    }
}
