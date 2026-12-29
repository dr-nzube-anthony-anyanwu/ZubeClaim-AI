using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Tests.Support;

/// <summary>Two settlement officers next to a claim desk.</summary>
public sealed class FinanceDesk : IDisposable
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public required ClaimDesk Claims { get; init; }
    public required SecureClient First { get; init; }
    public required SecureClient Second { get; init; }

    public static async Task<FinanceDesk> OpenAsync(ApiFactory factory, ClaimDesk? desk = null)
    {
        var claims = desk ?? await ClaimDesk.OpenAsync(factory);
        var world = new World(factory);
        return new FinanceDesk
        {
            Claims = claims,
            First = (await world.StaffAsync(claims.Insurer.Organization, StaffRole.SettlementOfficer)).Client,
            Second = (await world.StaffAsync(claims.Insurer.Organization, StaffRole.SettlementOfficer)).Client,
        };
    }

    /// <summary>A fully approved claim. The insurer pays 90% of the price.</summary>
    public async Task<Guid> ApprovedAsync(string price = "15000.00")
    {
        var id = await Claims.UnderReviewAsync(ClaimDesk.Line(price: price));
        using var decided = await ClaimDesk.DecideAsync(Claims.Reviewer, id, "MeetsPlan", null, price);
        Assert.Equal(HttpStatusCode.NoContent, decided.StatusCode);
        return id;
    }

    public async Task<Guid> PreparedAsync(Guid claim)
    {
        using var response = await First.PostAsync("/api/v1/settlements", new { claimId = claim });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
    }

    public static async Task<string> StepAsync(SecureClient client, Guid settlement, string step, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var response = await client.PostAsync($"/api/v1/settlements/{settlement}/{step}", new { reason = "Paid by mistake." });
        var text = await response.Content.ReadAsStringAsync(Cancel);
        Assert.True(response.StatusCode == expected, $"{step}: expected {expected}, got {response.StatusCode} {text}");
        return expected is HttpStatusCode.OK ? JsonDocument.Parse(text).RootElement.GetProperty("state").GetString()! : text;
    }

    public async Task<(string Cost, string Bank, string Total)> LedgerAsync()
    {
        var ledger = await First.JsonAsync("/api/v1/ledger");
        return (ledger.GetProperty("claimsCost").GetString()!, ledger.GetProperty("simulatedBank").GetString()!, ledger.GetProperty("total").GetString()!);
    }

    public async Task<JsonElement> ReconcileAsync()
    {
        using var response = await First.PostAsync("/api/v1/reconciliations");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }

    /// <summary>What the pretend payment company's own books say.</summary>
    public async Task<(long Count, decimal Sum)> ServiceBooksAsync()
    {
        await using var source = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = source.CreateCommand("SELECT count(*), COALESCE(sum(amount), 0) FROM paysim.payments WHERE payer_id = $1");
        command.Parameters.AddWithValue(Claims.Insurer.Organization.Id);
        await using var reader = await command.ExecuteReaderAsync(Cancel);
        await reader.ReadAsync(Cancel);
        return (reader.GetInt64(0), reader.GetDecimal(1));
    }

    public void Dispose()
    {
        Claims.Dispose();
        First.Dispose();
        Second.Dispose();
    }
}
