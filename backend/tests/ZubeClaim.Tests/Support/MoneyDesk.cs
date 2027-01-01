using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;

namespace ZubeClaim.Tests.Support;

/// <summary>The clinic's page about money, through the API.</summary>
public static class MoneyDesk
{
    public const string Root = "/api/v1/clinic-money";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static Task<JsonElement> OverviewAsync(SecureClient client) => client.JsonAsync(Root);

    public static async Task<(int Claims, string? Amount)> PartAsync(SecureClient client, string part)
    {
        var found = (await OverviewAsync(client)).GetProperty("parts").EnumerateArray().Single(p => p.GetProperty("part").GetString() == part);
        return (found.GetProperty("claims").GetInt32(), found.GetProperty("amount").GetString());
    }

    public static async Task<JsonElement?> ClaimAsync(SecureClient client, Guid claim) =>
        (await client.JsonAsync($"{Root}/claims")).EnumerateArray().Where(c => c.GetProperty("claimId").GetGuid() == claim).Select(c => (JsonElement?)c).SingleOrDefault();

    /// <summary>What the page says about one claim: kind, amount and since when. Null: nothing differs.</summary>
    public static async Task<(string? Kind, string? Amount, string? Since)?> DifferenceAsync(SecureClient client, Guid claim) =>
        await ClaimAsync(client, claim) is { } found && found.GetProperty("difference") is { ValueKind: JsonValueKind.Object } d
            ? (d.GetProperty("kind").GetString(), d.GetProperty("amount").GetString(), d.GetProperty("since").GetString()) : null;

    public static async Task<HttpResponseMessage> NoteAsync(SecureClient client, Guid insurer, string amount, string? reference, DateOnly? day = null, Guid? key = null, bool isAnother = false,
        params (Guid Claim, string Amount)[] claims)
    {
        var token = (await client.JsonAsync("/api/v1/auth/csrf")).GetProperty("token").GetString();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{Root}/received")
        {
            Content = JsonContent.Create(new
            {
                insurerId = insurer, amount, arrivedOn = day ?? Insurer.Today, way = "BankTransfer", reference, claims = claims.Select(c => new { claimId = c.Claim, amount = c.Amount }), isAnother,
            }),
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        request.Headers.Add("Idempotency-Key", (key ?? Guid.NewGuid()).ToString());
        return await client.Http.SendAsync(request, Cancel);
    }

    public static async Task<Guid> NotedAsync(SecureClient client, Guid insurer, string amount, string? reference, DateOnly? day = null, params (Guid Claim, string Amount)[] claims)
    {
        using var response = await NoteAsync(client, insurer, amount, reference, day, claims: claims);
        Assert.True(response.StatusCode is HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
    }

    public static async Task<HttpStatusCode> TakeBackAsync(SecureClient client, Guid note, string reason = "Typed by mistake.")
    {
        using var response = await client.PostAsync($"{Root}/received/{note}/take-back", new { reason });
        return response.StatusCode;
    }

    /// <summary>A claim that was sent some days ago. Nobody can wait that long, so it is written directly, as in the demo data.</summary>
    public static async Task<Guid> SentAsync(ClaimDesk desk, Guid clerk, int daysAgo, decimal price)
    {
        var (insurer, moment) = (desk.Insurer, DateTimeOffset.UtcNow.AddDays(-daysAgo));
        var check = EligibilityCheck.Record(insurer.Clinic.Id, insurer.Organization.Id, clerk, insurer.EnrollmentId, Insurer.Today, "CONSULT", new CoverageDecision(CoverageOutcome.Covered, CoverageReason.None), moment);
        var claim = Claim.Create(insurer.Clinic.Id, insurer.Organization.Id, insurer.MemberId, insurer.EnrollmentId, check.Id, Guid.NewGuid(), Insurer.Today, clerk, moment);
        List<ClaimEvent> history = [ClaimEvent.Record(claim, null, clerk, null, moment)];
        history.Add(ClaimEvent.Record(claim, claim.MoveTo(ClaimState.Submitted, ClaimParty.Provider), clerk, null, moment));
        var revision = ClaimRevision.Create(claim.Id, 1, moment);
        var line = ClaimLine.Create(revision.Id, 1, "CONSULT", "Fictional service", 1, price, moment);
        revision.SetContent(null, [line]);
        await using var database = World.SetupDatabase();
        await using var transaction = await database.Database.BeginTransactionAsync(Cancel);
        foreach (var step in new object[][] { [check], [claim], [revision], [line, .. history] })
        {
            database.AddRange(step);
            await database.SaveChangesAsync(Cancel);
        }

        revision.Submit(1, clerk, moment);
        await database.SaveChangesAsync(Cancel);
        await transaction.CommitAsync(Cancel);
        return claim.Id;
    }
}
