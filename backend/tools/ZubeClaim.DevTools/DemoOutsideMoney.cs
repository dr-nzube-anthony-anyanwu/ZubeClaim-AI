using Microsoft.EntityFrameworkCore;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Outside;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.DevTools;

/// <summary>Three made-up answers of the outside insurer, two of them for care that can be billed. Only staff of the clinic can note a bill, so none is written here.</summary>
internal static class DemoOutsideMoney
{
    private const string Oldest = "F-4001";

    public static async Task SeedAsync(ZubeClaimDbContext database, DateTimeOffset now)
    {
        var clinic = await database.Organizations.SingleAsync(o => o.DisplayName == "ZC-Fictional Eye Clinic");
        // The administrator may have closed or removed the example insurer. Then there is nothing to add to.
        if (await database.OutsideInsurers.FirstOrDefaultAsync(i => i.ProviderId == clinic.Id && i.Name == "ZC-Fictional Paper Health" && i.ClosedAt == null) is not { } insurer
            || await database.OutsideRecords.AnyAsync(r => r.ProviderId == clinic.Id && r.PatientNumber == Oldest))
        {
            return;
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        // The database's own rules stay on: whoever writes a record down must be the person the database sees.
        await database.Database.ExecuteSqlAsync($"SELECT set_config('app.user_id', {Guid.Empty.ToString()}, true)");
        (string Patient, int DaysAgo, OutsideAnswer Answer, decimal Amount, double AskedHours, OutsideRefusal? Refusal, string Service)[] answers =
        [
            (Oldest, 40, OutsideAnswer.Yes, 36_000m, 30, null, "Progressive lens"),
            ("F-4002", 3, OutsideAnswer.Partly, 20_000m, 5, OutsideRefusal.PriceTooHigh, "OCT scan"),
            ("F-4003", 6, OutsideAnswer.No, 0m, 52, OutsideRefusal.LimitReached, "Second pair of glasses"),
        ];
        foreach (var a in answers)
        {
            var (moment, isNo) = (now.AddDays(-a.DaysAgo), a.Answer is OutsideAnswer.No);
            var day = BusinessCalendar.Today(moment);
            var record = OutsideRecord.Create(insurer, Guid.NewGuid(), new OutsideFacts(a.Patient, "A.O.", day, a.Answer, OutsideWay.Email, "Fictional Agent One", moment.AddHours(-1), null, a.Amount,
                isNo ? null : day.AddDays(60), moment.AddHours(-1 - a.AskedHours), a.Refusal), 1, Guid.Empty, moment);
            database.Add(record);
            await database.SaveChangesAsync();
            database.Add(OutsideService.Create(record.Id, 1, a.Service, 1, EyeSide.NotStated, moment));
            await database.SaveChangesAsync();
        }

        await transaction.CommitAsync();
        Console.WriteLine($"Try the page Money with outside patient {Oldest}: treated 40 days ago, and no bill is noted.");
    }
}
