using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Tests.Support;

/// <summary>A fictional plan with "Eye care" above "Glasses". Glasses count pairs. No share for the patient, so the numbers are easy to follow.</summary>
public static class OpticalDesk
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static Task<ClaimDesk> OpenAsync(ApiFactory factory, string glasses = "5000.00", string eyeCare = "15000.00", int pairs = 1, int? moneyMonths = 24, int percent = 0) =>
        ClaimDesk.OpenAsync(factory, insurer => FillAsync(insurer, insurer.VersionId, glasses, eyeCare, pairs, moneyMonths, percent));

    public static async Task FillAsync(Insurer insurer, Guid versionId, string glasses, string eyeCare, int pairs, int? moneyMonths, int percent,
        string code = "GLASSES", string[]? continues = null, bool continuesEyeCare = false, string eyeCareCode = "EYE-CARE")
    {
        var version = $"/api/v1/plan-versions/{versionId}";
        var above = await insurer.AddAsync($"{version}/benefits", new { code = eyeCareCode, name = "Eye care", amountLimit = eyeCare, isLarger = true, continuesEarlierUse = continuesEyeCare });
        var pair = await insurer.AddAsync($"{version}/benefits", new { code, name = "Glasses", amountLimit = glasses, times = pairs, everyMonths = 24, counting = "Pairs", moneyMonths, largerId = above, continues = continues ?? [] });
        foreach (var (service, price, benefit, part) in new[] { ("FRAME", "20000.00", pair, "Frame"), ("LENS-SV", "9000.00", pair, "Lens"), ("LENS-PROG", "18000.00", pair, "Lens"),
            ("SPECS", "30000.00", pair, "CompleteGlasses"), ("COATING", "3000.00", pair, "Extra"), ("EYETEST", "12000.00", above, "None") })
        {
            await insurer.AddAsync($"{version}/services", new { code = service, description = $"Fictional {service}", isCovered = true, price, memberPercent = percent, waitingDays = 0, benefitId = benefit, part });
        }

        await insurer.AddAsync($"{version}/services", new { code = "OCT", description = "Fictional OCT", isCovered = true, price = "10000.00", memberPercent = 0, waitingDays = 0, asksEye = true, needsAuthorization = true });
    }

    public sealed record Item(string Code, int Quantity = 1, string? Price = null, string Eye = "NotStated")
    {
        public object Line => new { serviceCode = Code, description = $"Fictional {Code}", quantity = Quantity, unitPrice = Price ?? Prices[Code], eye = Eye };
    }

    private static readonly Dictionary<string, string> Prices = new()
    {
        ["FRAME"] = "20000.00", ["LENS-SV"] = "9000.00", ["LENS-PROG"] = "18000.00", ["SPECS"] = "30000.00", ["COATING"] = "3000.00", ["EYETEST"] = "12000.00", ["OCT"] = "10000.00",
    };

    public static async Task<Guid> DraftAsync(ClaimDesk desk, DateOnly? date, SecureClient? clerk, params Item[] items)
    {
        clerk ??= desk.Clerk;
        using var asked = await desk.Insurer.AskAsync(clerk, date);
        var check = (await asked.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("checkId").GetGuid();
        using var response = await desk.CreateAsync(check, Guid.NewGuid(), clerk);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
        await ClaimDesk.ExpectAsync(clerk, $"{id}/content", new { version = 1, note = (string?)null, lines = items.Select(i => i.Line) });
        return id;
    }

    public static async Task<Guid> SentAsync(ClaimDesk desk, DateOnly? date, SecureClient? clerk, params Item[] items)
    {
        var id = await DraftAsync(desk, date, clerk, items);
        await ClaimDesk.ExpectAsync(clerk ?? desk.Clerk, $"{id}/submit", new { revision = 1 });
        await ClaimDesk.StepAsync(desk.Reviewer, id, "take");
        return id;
    }

    /// <summary>What the reviewer's page suggests, line by line.</summary>
    public static async Task<string[]> SuggestedAsync(ClaimDesk desk, Guid claim) => [.. (await LinesAsync(desk.Reviewer, claim)).Select(l => l.GetProperty("suggested").GetString()!)];

    public static async Task<List<JsonElement>> LinesAsync(SecureClient client, Guid claim) =>
        [.. (await client.JsonAsync($"/api/v1/claims/{claim}")).GetProperty("revisions").EnumerateArray().Last().GetProperty("lines").EnumerateArray()];

    public static async Task<HttpStatusCode> DecideAsync(ClaimDesk desk, Guid claim, params string[] allowed)
    {
        using var response = await ClaimDesk.DecideAsync(desk.Reviewer, claim, "Other", "A fictional reason.", allowed);
        return response.StatusCode;
    }

    /// <summary>Accepts what the page suggests, and returns it.</summary>
    public static async Task<string[]> DecideAsSuggestedAsync(ClaimDesk desk, Guid claim)
    {
        var suggested = await SuggestedAsync(desk, claim);
        Assert.Equal(HttpStatusCode.NoContent, await DecideAsync(desk, claim, suggested));
        return suggested;
    }

    /// <summary>Frames and lenses left, money left for glasses, and for all eye care.</summary>
    public static async Task<(int? Frames, int? Lenses, decimal? Glasses, decimal? EyeCare)> LeftAsync(ClaimDesk desk, DateOnly? date = null, bool forClinic = false, Guid? version = null, string code = "GLASSES")
    {
        await using var source = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = source.CreateCommand($"""
            SELECT r.frames_left, r.lenses_left, r.amount_left, r.larger_left FROM app.plan_benefits b
            CROSS JOIN LATERAL app.benefit_room('{desk.Insurer.MemberId}', b.id, '{date ?? Insurer.Today:yyyy-MM-dd}', NULL, {forClinic}) r
            WHERE b.plan_version_id = '{version ?? desk.Insurer.VersionId}' AND b.code = '{code}'
            """);
        await using var row = await command.ExecuteReaderAsync(Cancel);
        Assert.True(await row.ReadAsync(Cancel));
        return (row[0] as int?, row[1] as int?, row[2] as decimal?, row[3] as decimal?);
    }

    /// <summary>A second clinic with its own contract and clerk.</summary>
    public static async Task<SecureClient> OtherClinicAsync(ApiFactory factory, ClaimDesk desk)
    {
        var clinic = await World.OrganizationAsync(OrganizationType.Provider);
        await desk.Insurer.AddAsync("/api/v1/contracts", new { providerId = clinic.Id, startsOn = Insurer.Today.AddDays(-150) });
        return (await new World(factory).StaffAsync(clinic, StaffRole.ProviderClerk)).Client;
    }
}
