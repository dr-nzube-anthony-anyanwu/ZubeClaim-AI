using Microsoft.EntityFrameworkCore;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Outside;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.DevTools;

/// <summary>Two made-up answers of an insurer outside ZubeClaim, so that the clinic's administrator can check them alone.</summary>
internal static class DemoOutside
{
    private const string Clinic = "ZC-Fictional Eye Clinic";
    private const string Insurer = "ZC-Fictional Paper Health";

    public static async Task SeedAsync(ZubeClaimDbContext database, DateTimeOffset now)
    {
        var clinic = await database.Organizations.SingleAsync(o => o.DisplayName == Clinic);
        if (await database.OutsideInsurers.AnyAsync(i => i.ProviderId == clinic.Id))
        {
            return;
        }

        var today = BusinessCalendar.Today(now);
        await using var transaction = await database.Database.BeginTransactionAsync();
        // The database's own rules stay on: whoever writes a record down must be the person the database sees.
        await database.Database.ExecuteSqlAsync($"SELECT set_config('app.user_id', {Guid.Empty.ToString()}, true)");
        var insurer = OutsideInsurer.Create(clinic.Id, Insurer, Guid.Empty, now);
        database.Add(insurer);
        await database.SaveChangesAsync();
        (OutsideFacts Facts, string Service, int Quantity, EyeSide Eye)[] answers =
        [
            (new("F-2001", "A.O.", today, OutsideAnswer.Yes, OutsideWay.Telephone, "Fictional Agent One", now.AddHours(-3), "PH-4411", 36_000m, today.AddDays(30)), "Progressive lens", 2, EyeSide.Both),
            (new("F-2002", "C.E.", today, OutsideAnswer.Partly, OutsideWay.Portal, "Fictional Agent Two", now.AddHours(-2), null, 20_000m, today.AddDays(14)), "OCT scan", 1, EyeSide.Left),
        ];
        foreach (var (facts, service, quantity, eye) in answers)
        {
            var record = OutsideRecord.Create(insurer, Guid.NewGuid(), facts, 1, Guid.Empty, now);
            database.Add(record);
            await database.SaveChangesAsync();
            database.Add(OutsideService.Create(record.Id, 1, service, quantity, eye, now));
            await database.SaveChangesAsync();
        }

        await transaction.CommitAsync();
        Console.WriteLine($"Try checking an outside answer as {Clinic}: patient F-2001 at {Insurer}.");
    }
}
