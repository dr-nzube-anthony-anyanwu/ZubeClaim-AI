using Microsoft.EntityFrameworkCore;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.DevTools;

/// <summary>A made-up request that the insurer has not answered in time, so that nobody has to wait an hour to see one.</summary>
internal static class DemoWaiting
{
    private const string Number = "SYN-WAIT-0001";

    public static async Task SeedAsync(ZubeClaimDbContext database, DateTimeOffset now)
    {
        var insurer = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Health Plan");
        var clinic = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Eye Clinic");
        if (await database.InsuredMembers.AnyAsync(m => m.InsurerId == insurer.Id && m.MemberNumber == Number))
        {
            return;
        }

        var today = BusinessCalendar.Today(now);
        var version = await (from v in database.PlanVersions
                             join p in database.Plans on v.PlanId equals p.Id
                             where p.InsurerId == insurer.Id && p.Name == "ZC-Fictional Eye Care Complete" && v.PublishedAt != null && v.StartsOn <= today && v.EndsOn >= today
                             select v).FirstOrDefaultAsync();
        if (version is null)
        {
            Console.WriteLine("The example of a late answer was left out, because its plan is not valid today.");
            return;
        }

        // The database's own rules stay on, so somebody at the insurance desk must ask.
        var clerk = await database.StaffMemberships.Where(m => m.OrganizationId == clinic.Id && m.Status == MembershipStatus.Active && (m.Duties & ClinicDuties.InsuranceDesk) != 0)
            .OrderBy(m => m.CreatedAt).Select(m => m.UserId).FirstOrDefaultAsync();
        if (clerk == Guid.Empty)
        {
            Console.WriteLine($"The example of a late answer comes later: first let the administrator of {clinic.DisplayName} join, then run this command again.");
            return;
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        await database.Database.ExecuteSqlAsync($"SELECT set_config('app.user_id', {clerk.ToString()}, true), set_config('app.org_id', {clinic.Id.ToString()}, true)");
        var member = InsuredMember.Create(insurer.Id, Number, "Fictional Waiting Patient", new DateOnly(1986, 8, 21), null, now);
        database.Add(member);
        await database.SaveChangesAsync();
        var enrollment = Enrollment.Create(insurer.Id, member.Id, version, version.StartsOn, version.EndsOn, now);
        database.Add(enrollment);
        await database.SaveChangesAsync();

        // Asked two hours ago. The insurer has one hour, so its time is over.
        var asked = now.AddHours(-2);
        var check = EligibilityCheck.Record(clinic.Id, insurer.Id, clerk, enrollment.Id, today, "OCT", new CoverageDecision(CoverageOutcome.Covered, CoverageReason.None), asked);
        database.Add(check);
        await database.SaveChangesAsync();
        var hours = await database.Database.SqlQuery<int>($"SELECT app.answer_hours({insurer.Id}) AS \"Value\"").SingleAsync();
        var request = TreatmentAuthorization.Request(clinic.Id, insurer.Id, member.Id, enrollment.Id, check.Id, Guid.NewGuid(), today, "Swelling behind the retina must be measured.", null, 30, clerk, asked,
            answerHours: hours);
        database.Add(request);
        await database.SaveChangesAsync();
        database.Add(AuthorizationLine.Create(request.Id, 1, "OCT", "OCT scan", 1, 35_000m, asked));
        database.Add(AuthorizationEvent.Record(request, null, clerk, null, asked));
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine($"Try a request without an answer in time: member {Number}, as the clinic or as a reviewer.");
    }
}
