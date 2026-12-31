using Microsoft.EntityFrameworkCore;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.DevTools;

/// <summary>A made-up patient who has used nothing yet, for trying cost estimates. No estimate is made, so that it can be tried.</summary>
internal static class DemoPrices
{
    private const string Number = "SYN-PRICE-0001";

    public static async Task SeedAsync(ZubeClaimDbContext database, DateTimeOffset now)
    {
        var insurer = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Health Plan");
        if (await database.InsuredMembers.AnyAsync(m => m.InsurerId == insurer.Id && m.MemberNumber == Number))
        {
            return;
        }

        var today = BusinessCalendar.Today(now);
        var version = await (from v in database.PlanVersions
                             join p in database.Plans on v.PlanId equals p.Id
                             where p.InsurerId == insurer.Id && p.Name == "ZC-Fictional Clear Sight" && v.PublishedAt != null && v.StartsOn <= today && v.EndsOn >= today
                             select v).FirstOrDefaultAsync();
        if (version is null)
        {
            Console.WriteLine("The example of a cost estimate was left out, because its plan is not valid today.");
            return;
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        var member = InsuredMember.Create(insurer.Id, Number, "Fictional Price Patient", new DateOnly(1982, 11, 5), null, now);
        database.Add(member);
        await database.SaveChangesAsync();
        database.Add(Enrollment.Create(insurer.Id, member.Id, version, version.StartsOn, version.EndsOn, now));
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine($"Try a cost estimate with member {Number}, born {member.DateOfBirth:yyyy-MM-dd}, service FRAME.");
    }
}
