using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;

namespace ZubeClaim.Tests.Support;

/// <summary>Requests for authorization through the API. The plan asks for one for progressive lenses (two in 24 months) and for laser treatment.</summary>
public static class AuthorizationDesk
{
    public const string Root = "/api/v1/authorizations";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static Task<ClaimDesk> OpenAsync(ApiFactory factory, DateOnly? born = null) => ClaimDesk.OpenAsync(factory, async insurer =>
    {
        var version = $"/api/v1/plan-versions/{insurer.VersionId}";
        var lenses = await insurer.AddAsync($"{version}/benefits", new { code = "LENSES", name = "Lenses", times = 2, everyMonths = 24 });
        await insurer.AddAsync($"{version}/services", Service("LENS", "20000.00", lenses, true));
        await insurer.AddAsync($"{version}/services", Service("BASIC", "5000.00", lenses, false));
        await insurer.AddAsync($"{version}/services", Service("LASER", "300000.00", null, true));
    }, born);

    private static object Service(string code, string price, Guid? benefit, bool needs) => new
    {
        code,
        description = $"Fictional {code}",
        isCovered = true,
        price,
        memberPercent = 10,
        waitingDays = 0,
        category = "Lenses",
        benefitId = benefit,
        needsAuthorization = needs,
    };

    public static async Task<HttpResponseMessage> AskAsync(SecureClient client, Guid check, Guid key, string? late, params (string Code, int Quantity, string Price)[] services)
    {
        var token = (await client.JsonAsync("/api/v1/auth/csrf")).GetProperty("token").GetString();
        using var request = new HttpRequestMessage(HttpMethod.Post, Root)
        {
            Content = JsonContent.Create(new
            {
                eligibilityCheckId = check,
                reason = "A fictional reason for care.",
                lateReason = late,
                services = services.Select(s => new { serviceCode = s.Code, quantity = s.Quantity, unitPrice = s.Price }),
            }),
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        request.Headers.Add("Idempotency-Key", key.ToString());
        return await client.Http.SendAsync(request, Cancel);
    }

    public static async Task<Guid> CheckAsync(ClaimDesk desk, DateOnly? date = null) => (await desk.Insurer.AnswerAsync(date, "LENS")).GetProperty("checkId").GetGuid();

    public static async Task<Guid> RequestedAsync(ClaimDesk desk, DateOnly? date = null, string? late = null, params (string Code, int Quantity, string Price)[] services)
    {
        using var response = await AskAsync(desk.Clerk, await CheckAsync(desk, date), Guid.NewGuid(), late, services.Length == 0 ? [("LENS", 1, "20000.00")] : services);
        Assert.True(response.StatusCode is HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Cancel));
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
    }

    public static async Task<Guid> TakenAsync(ClaimDesk desk, DateOnly? date = null, params (string Code, int Quantity, string Price)[] services)
    {
        var id = await RequestedAsync(desk, date, null, services);
        await StepAsync(desk.Reviewer, id, "take");
        return id;
    }

    public static async Task<Guid> ApprovedAsync(ClaimDesk desk, DateOnly? date = null, int quantity = 1)
    {
        var id = await TakenAsync(desk, date, ("LENS", quantity, "20000.00"));
        await DecideAsync(desk.Reviewer, id, HttpStatusCode.NoContent, $"{quantity * 20000}.00");
        return id;
    }

    public static Task<JsonElement> ReadAsync(SecureClient client, Guid id) => client.JsonAsync($"{Root}/{id}");
    public static async Task<string> StateAsync(SecureClient client, Guid id) => (await ReadAsync(client, id)).GetProperty("summary").GetProperty("state").GetString()!;
    public static async Task<int> VersionAsync(SecureClient client, Guid id) => (await ReadAsync(client, id)).GetProperty("version").GetInt32();

    public static async Task StepAsync(SecureClient client, Guid id, string step, HttpStatusCode expected = HttpStatusCode.NoContent, bool agreed = true, int? version = null)
    {
        version ??= await VersionAsync(client, id);
        using var response = await client.PostAsync($"{Root}/{id}/{step}", new { version, message = "A fictional message.", agreed, note = "A fictional note." });
        Assert.True(expected == response.StatusCode, $"{step}: expected {expected}, got {response.StatusCode} {await response.Content.ReadAsStringAsync(Cancel)}");
    }

    public static async Task<HttpStatusCode> TryDecideAsync(SecureClient client, Guid id, params string[] allowed)
    {
        var request = await ReadAsync(client, id);
        var lines = request.GetProperty("lines").EnumerateArray().Select((l, i) => new { lineId = l.GetProperty("id").GetGuid(), allowed = allowed[i] }).ToList();
        using var response = await client.PostAsync($"{Root}/{id}/decisions", new { version = request.GetProperty("version").GetInt32(), note = "A fictional note.", lines });
        return response.StatusCode;
    }

    public static async Task DecideAsync(SecureClient client, Guid id, HttpStatusCode expected, params string[] allowed) => Assert.Equal(expected, await TryDecideAsync(client, id, allowed));

    /// <summary>A draft claim for the same person, treated on the given day.</summary>
    public static async Task<Guid> ClaimAsync(ClaimDesk desk, DateOnly? date, params (string Code, int Quantity, string Price)[] lines)
    {
        using var response = await desk.CreateAsync(await CheckAsync(desk, date), Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/content", new { version = 1, note = (string?)null, lines = lines.Select(l => ClaimDesk.Line(l.Code, l.Price, l.Quantity)) });
        return id;
    }

    public static async Task<HttpStatusCode> UseAsync(SecureClient client, Guid claim, Guid authorization, bool remove = false)
    {
        using var response = await client.PostAsync($"/api/v1/claims/{claim}/authorization", new { version = await ClaimDesk.VersionAsync(client, claim), authorizationId = authorization, remove });
        return response.StatusCode;
    }

    public static async Task SendAsync(ClaimDesk desk, Guid claim, int revision = 1)
    {
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{claim}/submit", new { revision });
        await ClaimDesk.StepAsync(desk.Reviewer, claim, "take");
    }

    /// <summary>What counts against the person right now: holds, claim uses, and what is left of the lenses and of the year, as the insurer sees it.</summary>
    public static async Task<(int Holds, int Uses, int LensesLeft, decimal YearLeft)> CountedAsync(ClaimDesk desk, bool forClinic = false)
    {
        var i = desk.Insurer;
        await using var source = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = source.CreateCommand($"""
            SELECT (SELECT COALESCE(sum(units), 0)::int FROM app.active_holds('{i.MemberId}', NULL, {forClinic})),
              (SELECT COALESCE(sum(units), 0)::int FROM app.benefit_uses WHERE member_id = '{i.MemberId}' AND released_at IS NULL AND (NOT {forClinic} OR app.is_effective(decision_id))),
              (SELECT r.units_left FROM app.plan_benefits b CROSS JOIN LATERAL app.benefit_room('{i.MemberId}', b.id, '{Insurer.Today:yyyy-MM-dd}', NULL, {forClinic}) r WHERE b.plan_version_id = '{i.VersionId}'),
              app.yearly_left('{i.MemberId}', '{i.VersionId}', {forClinic})
            """);
        await using var row = await command.ExecuteReaderAsync(Cancel);
        await row.ReadAsync(Cancel);
        return (row.GetInt32(0), row.GetInt32(1), row.GetInt32(2), row.GetDecimal(3));
    }

    public static async Task<object?> OwnerAsync(string sql)
    {
        await using var source = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = source.CreateCommand(sql);
        return await command.ExecuteScalarAsync(Cancel);
    }

    public static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();

    public static string Day(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public static int Count(JsonElement dashboard, string key) => MemberDesk.Tile(dashboard, key).GetProperty("count").GetInt32();

    public static async Task<(string? Finding, string? Most)> LineAsync(SecureClient client, Guid claim)
    {
        var line = (await client.JsonAsync($"/api/v1/claims/{claim}")).GetProperty("revisions").EnumerateArray().Last().GetProperty("lines")[0];
        return (Text(line, "finding"), Text(line, "most"));
    }

    public static async Task<HttpStatusCode> StatusAsync(SecureClient client, string path)
    {
        using var response = await client.Http.GetAsync(new Uri(path, UriKind.Relative), Cancel);
        return response.StatusCode;
    }

    public static Task<object?> HoldAsync(Guid authorization, string what) => OwnerAsync($"SELECT {what} FROM app.authorization_holds WHERE authorization_id = '{authorization}'");

    /// <summary>Everything the clinic and the insured person can read about a request, except its version number.</summary>
    public static async Task<string> PublicViewAsync(ClaimDesk desk, SecureClient member, Guid id)
    {
        var request = await ReadAsync(desk.Clerk, id);
        var cover = (await member.JsonAsync("/api/v1/my/coverage"))[0];
        return string.Join('\n', request.EnumerateObject().Where(p => p.Name != "version").Select(p => p.ToString())
            .Append((await member.JsonAsync("/api/v1/my/authorizations")).GetRawText()).Append(cover.GetRawText())
            .Append((await desk.Clerk.JsonAsync("/api/v1/dashboard")).GetRawText()).Append((await desk.Clerk.JsonAsync("/api/v1/notices")).GetRawText())
            .Append((await CountedAsync(desk, true)).ToString()));
    }

    public static async Task<string?> DirectAsync(ClaimDesk desk, Guid claim, Guid reviewer, string allowed, string member, string payer)
    {
        var line = await OwnerAsync($"SELECT l.id FROM app.claim_lines l JOIN app.claim_revisions r ON r.id = l.revision_id WHERE r.claim_id = '{claim}'");
        var revision = await OwnerAsync($"SELECT id FROM app.claim_revisions WHERE claim_id = '{claim}'");
        await using var connection = new NpgsqlConnection(TestSettings.AppDatabase);
        await connection.OpenAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        async Task Run(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync(Cancel);
        }

        var decision = Guid.NewGuid();
        await Run($"SELECT set_config('app.user_id', '{reviewer}', true), set_config('app.org_id', '{desk.Insurer.Organization.Id}', true)");
        await Run($"""
            INSERT INTO app.claim_decisions (id, claim_id, revision_id, round, outcome, reason, note, submitted, allowed, member_pays, insurer_pays, rule_version, needs_second_approval, decided_by, decided_at)
              VALUES ('{decision}', '{claim}', '{revision}', 1, 'Approved', 'MeetsPlan', 'x', {allowed}, {allowed}, {member}, {payer}, 't', false, '{reviewer}', now())
            """);
        try
        {
            await Run($"INSERT INTO app.claim_decision_lines (id, decision_id, line_id, finding, allowed, member_pays, insurer_pays) VALUES (gen_random_uuid(), '{decision}', '{line}', 'None', {allowed}, {member}, {payer})");
            return null;
        }
        catch (PostgresException problem)
        {
            return problem.SqlState;
        }
    }
}
