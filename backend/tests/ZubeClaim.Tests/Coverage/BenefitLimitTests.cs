using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Coverage;

/// <summary>Benefits through the API and the real database (ADR-033).</summary>
public sealed class BenefitLimitTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private static readonly DateOnly Today = Insurer.Today;

    [Fact]
    public async Task Benefit_is_used_up_refused_and_given_back_by_an_appeal()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        var first = await UnderReviewAsync(desk, Today, ("FRAME", 1, "65000.00"));
        var line = await LineAsync(desk.Reviewer, first);
        Assert.Equal(("50000.00", "50000.00", "Frames", 1, "50000.00"), (Text(line, "most"), Text(line, "suggested"), Text(line.GetProperty("benefit"), "name"),
            line.GetProperty("benefit").GetProperty("unitsLeft").GetInt32(), Text(line.GetProperty("benefit"), "amountLeft")));
        Assert.Equal(JsonValueKind.Null, (await LineAsync(desk.Clerk, first)).GetProperty("benefit").ValueKind); // the clinic learns no figures
        await DecideAsync(desk.Reviewer, first, HttpStatusCode.NoContent, "50000.00");
        Assert.Equal((1L, 45_000m), await UsesAsync(desk));

        var answer = await desk.Insurer.AnswerAsync(service: "FRAME");
        Assert.Equal(("NotCovered", "BenefitUsedUp"), (Text(answer, "outcome"), Text(answer, "reason")));
        Assert.Equal(["checkId", "currency", "isPartlyUsed", "memberShare", "needsAuthorization", "outcome", "planName", "reason", "validUntil"],
            answer.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)); // not when, not where, not how much
        var second = await UnderReviewAsync(desk, Today.AddDays(-30), ("FRAME", 1, "50000.00"));
        Assert.Equal(("BenefitUsedUp", "0.00"), (Text(await LineAsync(desk.Reviewer, second), "finding"), Text(await LineAsync(desk.Reviewer, second), "most")));
        await DecideAsync(desk.Reviewer, second, HttpStatusCode.UnprocessableEntity, "1.00");

        // The clinic appeals the first decision, and the new reviewer refuses it: the benefit is free again.
        await ClaimDesk.StepAsync(desk.Clerk, first, "appeal");
        await ClaimDesk.StepAsync(desk.SecondReviewer, first, "take");
        Assert.Equal("50000.00", Text(await LineAsync(desk.SecondReviewer, first), "most")); // its own earlier use does not count against it
        await DecideAsync(desk.SecondReviewer, first, HttpStatusCode.NoContent, "0.00");
        Assert.Equal((0L, 0m), await UsesAsync(desk));
        await DecideAsync(desk.Reviewer, second, HttpStatusCode.NoContent, "50000.00");
    }

    [Fact]
    public async Task Earlier_version_of_the_same_claim_uses_up_nothing()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        var id = await UnderReviewAsync(desk, Today, ("FRAME", 1, "50000.00"));
        await ClaimDesk.StepAsync(desk.Reviewer, id, "ask");
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/content", new { version = await ClaimDesk.VersionAsync(desk.Clerk, id), note = "Corrected.", lines = new[] { ClaimDesk.Line("FRAME", "48000.00") } });
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/submit", new { revision = 2 });
        await ClaimDesk.StepAsync(desk.Reviewer, id, "take");

        var versions = (await desk.Reviewer.JsonAsync($"/api/v1/claims/{id}")).GetProperty("revisions").EnumerateArray().Select(r => r.GetProperty("lines")[0]).ToList();
        Assert.Equal([("50000.00", "50000.00"), ("48000.00", "48000.00")], versions.Select(l => (Text(l, "most"), Text(l, "suggested"))));
        await DecideAsync(desk.Reviewer, id, HttpStatusCode.NoContent, "48000.00");
    }

    [Fact]
    public async Task Reviewers_deciding_together_cannot_use_the_same_benefit_twice()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        var claims = new List<Guid>();
        for (var i = 0; i < 6; i++)
        {
            claims.Add(await UnderReviewAsync(desk, Today.AddDays(-i), ("LENS", 1, "20000.00")));
        }

        var results = await Task.WhenAll(claims.Select(async id =>
        {
            using var response = await ClaimDesk.DecideAsync(desk.Reviewer, id, "MeetsPlan", null, "20000.00");
            return response.StatusCode;
        }));

        Assert.Equal(2, results.Count(r => r is HttpStatusCode.NoContent)); // two pieces in 24 months
        Assert.Equal(4, results.Count(r => r is HttpStatusCode.UnprocessableEntity));
        Assert.Equal((2L, 36_000m), await UsesAsync(desk));
    }

    [Fact]
    public async Task Money_limit_is_shared_by_services_and_the_last_part_is_exact()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        var first = await UnderReviewAsync(desk, Today, ("OCT", 1, "35000.00"));
        await DecideAsync(desk.Reviewer, first, HttpStatusCode.NoContent, "35000.00"); // the insurer pays 31,500 of 46,500

        var partly = await desk.Insurer.AnswerAsync(service: "FIELDS");
        Assert.Equal(("Covered", true, JsonValueKind.Null), (Text(partly, "outcome"), partly.GetProperty("isPartlyUsed").GetBoolean(), partly.GetProperty("memberShare").ValueKind));
        var second = await UnderReviewAsync(desk, Today, ("FIELDS", 1, "25000.00"), ("OCT", 1, "35000.00"));
        var claim = await desk.Reviewer.JsonAsync($"/api/v1/claims/{second}");
        var lines = claim.GetProperty("revisions")[0].GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal((("15000.00", "15000.00"), ("16666.67", "0.00")), ((Text(lines[0], "most"), Text(lines[0], "suggested")), (Text(lines[1], "most"), Text(lines[1], "suggested"))));

        await DecideAsync(desk.Reviewer, second, HttpStatusCode.UnprocessableEntity, "15000.00", "0.01");
        await DecideAsync(desk.Reviewer, second, HttpStatusCode.NoContent, "0.00", "15000.00"); // the reviewer may prefer the second service
        Assert.Equal((2L, 45_000m), await UsesAsync(desk)); // 31,500 and 13,500
    }

    [Fact]
    public async Task Uses_count_after_a_renewal_and_before_an_older_service()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        await DecideAsync(desk.Reviewer, await UnderReviewAsync(desk, Today, ("FRAME", 1, "50000.00")), HttpStatusCode.NoContent, "50000.00");
        var older = await desk.Insurer.AnswerAsync(Today.AddDays(-40), "FRAME");
        Assert.Equal("BenefitUsedUp", Text(older, "reason")); // sent later, but the service was earlier

        // The plan is renewed with a copy, and the member moves to it without a gap.
        var insurer = desk.Insurer;
        var renewed = await insurer.AddAsync($"/api/v1/plans/{insurer.PlanId}/versions", new { startsOn = Today.AddDays(151), endsOn = Today.AddDays(500), annualLimit = "400000.00" });
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{renewed}/copy", new { fromVersionId = insurer.VersionId }, HttpStatusCode.NoContent);
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{renewed}/copy", new { fromVersionId = insurer.VersionId }, HttpStatusCode.UnprocessableEntity);
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{renewed}/publish", new { }, HttpStatusCode.NoContent);
        var plans = (await insurer.Admin.JsonAsync("/api/v1/plans"))[0].GetProperty("versions").EnumerateArray().ToList();
        Assert.Equal(Shape(plans[0]), Shape(plans[1]));

        var benefit = await OwnerAsync($"SELECT id FROM app.plan_benefits WHERE plan_version_id = '{renewed}' AND code = 'FRAMES'");
        async Task<object?> Room(string what, int days) => await OwnerAsync(
            $"SELECT {what} FROM app.benefit_room('{insurer.MemberId}', '{benefit}', '{Today.AddDays(days):yyyy-MM-dd}', NULL, false)");
        Assert.Equal((0, 50_000m), ((int)(await Room("units_left", 200))!, (decimal)(await Room("amount_left", 200))!)); // pieces still count, money starts again
        Assert.Equal(1, (int)(await Room("units_left", 740))!);
    }

    [Fact]
    public async Task Second_reviewer_and_reversal_give_the_benefit_back_and_a_waiting_decision_stays_secret()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        await desk.Insurer.ExpectAsync(HttpMethod.Post, "/api/v1/insurer-settings/second-approval", new { amount = "1000.00" }, HttpStatusCode.NoContent);
        var id = await UnderReviewAsync(desk, Today, ("FRAME", 1, "50000.00"));
        await DecideAsync(desk.Reviewer, id, HttpStatusCode.NoContent, "50000.00");
        Assert.Equal((1L, 45_000m), await UsesAsync(desk));
        Assert.Equal("Covered", Text(await desk.Insurer.AnswerAsync(service: "FRAME"), "outcome")); // "used up" would tell the clinic the secret

        await ClaimDesk.ExpectAsync(desk.SecondReviewer, $"{id}/confirm", new { version = await ClaimDesk.VersionAsync(desk.SecondReviewer, id), agreed = false, note = "Please look again." });
        Assert.Equal((0L, 0m), await UsesAsync(desk));
        await desk.Insurer.ExpectAsync(HttpMethod.Post, "/api/v1/insurer-settings/second-approval", new { amount = "250000.00" }, HttpStatusCode.NoContent);
        await ClaimDesk.StepAsync(desk.SecondReviewer, id, "take");
        await DecideAsync(desk.SecondReviewer, id, HttpStatusCode.NoContent, "50000.00");
        Assert.Equal("BenefitUsedUp", Text(await desk.Insurer.AnswerAsync(service: "FRAME"), "reason"));

        using var finance = await FinanceDesk.OpenAsync(factory, desk);
        var payment = await finance.PreparedAsync(id);
        Assert.Equal("Paid", await FinanceDesk.StepAsync(finance.Second, payment, "authorize"));
        Assert.Equal((1L, 45_000m), await UsesAsync(desk));
        using var reversal = await finance.First.PostAsync($"/api/v1/settlements/{payment}/reverse", new { reason = "Paid by mistake." });
        var back = (await reversal.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
        Assert.Equal((1L, 45_000m), await UsesAsync(desk)); // prepared is not yet taken back
        Assert.Equal("Paid", await FinanceDesk.StepAsync(finance.Second, back, "authorize"));
        Assert.Equal((0L, 0m), await UsesAsync(desk));
    }

    [Fact]
    public async Task Database_keeps_the_limit_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        var id = await UnderReviewAsync(desk, Today, ("FRAME", 2, "50000.00"));
        var insurer = desk.Insurer.Organization.Id;
        var reviewer = await MemberPortalTests.UserIdAsync(desk.Reviewer);
        var line = await OwnerAsync($"SELECT l.id FROM app.claim_lines l JOIN app.claim_revisions r ON r.id = l.revision_id WHERE r.claim_id = '{id}'");
        var revision = await OwnerAsync($"SELECT id FROM app.claim_revisions WHERE claim_id = '{id}'");
        string Decide(string allowed, string member, string payer) => $"""
            WITH d AS (INSERT INTO app.claim_decisions (id, claim_id, revision_id, round, outcome, reason, note, submitted, allowed, member_pays, insurer_pays, rule_version, needs_second_approval, decided_by, decided_at)
              VALUES ('00000000-0000-7000-8000-{Guid.NewGuid().ToString("N")[..12]}', '{id}', '{revision}', 1, 'PartiallyApproved', 'Other', 'x', 200000, {allowed}, {member}, {payer}, 't', false, '{reviewer}', now()) RETURNING id) SELECT id FROM d
            """;
        await using var connection = new NpgsqlConnection(TestSettings.AppDatabase);
        await connection.OpenAsync(Cancel);
        foreach (var (allowed, member, payer, expected) in new[] { ("100000", "10000", "90000", "ZC006"), ("50000", "0", "50000.01", "23514"), ("50000", "5000", "45000", null) })
        {
            await using var transaction = await connection.BeginTransactionAsync(Cancel);
            await RunAsync(connection, $"SELECT set_config('app.user_id', '{reviewer}', true), set_config('app.org_id', '{insurer}', true)");
            var state = await StateAsync(async () =>
            {
                var decision = await RunAsync(connection, Decide(allowed, member, payer));
                await RunAsync(connection, $"INSERT INTO app.claim_decision_lines (id, decision_id, line_id, finding, allowed, member_pays, insurer_pays) VALUES (gen_random_uuid(), '{decision}', '{line}', 'None', {allowed}, {member}, {payer})");
            });
            Assert.Equal(expected, state);
            await transaction.RollbackAsync(Cancel);
        }

        // Nobody using the API can write or end a use, or change a published benefit.
        const string denied = PostgresErrorCodes.InsufficientPrivilege;
        foreach (var sql in new[] { "INSERT INTO app.benefit_uses (id) VALUES (gen_random_uuid())", "UPDATE app.benefit_uses SET released_at = now()", "DELETE FROM app.benefit_uses",
            "UPDATE app.plan_benefits SET amount_limit = 1", $"SELECT app.benefit_room('{id}', '{id}', now()::date, NULL, false)" })
        {
            await MemberPortalTests.RefusedAsync(reviewer, insurer, denied, sql);
        }

        Assert.Equal("ZC001", await StateAsync(() => OwnerAsync($"UPDATE app.plan_benefits SET amount_limit = 1 WHERE plan_version_id = '{desk.Insurer.VersionId}'")));
        var other = await World.OrganizationAsync(OrganizationType.Insurer);
        var stranger = await new World(factory).PersonAsync();
        await World.JoinAsync(stranger, other, StaffRole.ClaimsReviewer);
        foreach (var sql in new[] { "SELECT count(*) FROM app.benefit_uses", "SELECT count(*) FROM app.plan_benefits", $"SELECT count(*) FROM app.claim_benefits('{id}')" })
        {
            Assert.Equal(0L, await MemberPortalTests.AskAsync(stranger.UserId, other.Id, sql));
        }
    }

    [Fact]
    public async Task Pieces_in_any_period_agree_with_an_independent_calculation()
    {
        // The same function on its own small tables, against a slow and simple count of every possible period. Nothing is kept.
        await using var connection = new NpgsqlConnection(TestSettings.MigrationDatabase);
        await connection.OpenAsync(Cancel);
        var text = (string)(await RunAsync(connection, "SELECT pg_get_functiondef('app.limit_room(uuid,uuid,date,uuid,boolean)'::regprocedure)"))!;
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        await RunAsync(connection, "CREATE SCHEMA trial; CREATE TABLE trial.benefits AS SELECT * FROM app.plan_benefits WITH NO DATA; CREATE TABLE trial.uses AS SELECT * FROM app.benefit_uses WITH NO DATA");
        await RunAsync(connection, text.Replace("app.limit_room", "trial.room", StringComparison.Ordinal).Replace("app.plan_benefits", "trial.benefits", StringComparison.Ordinal)
            .Replace("app.benefit_uses", "trial.uses", StringComparison.Ordinal));
        var random = new Random(24);
        var start = new DateOnly(2023, 1, 1);
        for (var round = 0; round < 150; round++)
        {
            int times = random.Next(1, 5), months = random.Next(1, 26);
            var uses = Enumerable.Range(0, random.Next(0, 9)).Select(_ => (Date: start.AddDays(random.Next(0, 1_200)), Units: random.Next(1, 3))).ToList();
            var values = string.Join(',', uses.Select(u => $"('{Guid.Empty}'::uuid, '{Guid.Empty}'::uuid, 'B', '{u.Date:yyyy-MM-dd}'::date, {u.Units}, gen_random_uuid(), '{Guid.Empty}'::uuid)"));
            await RunAsync(connection, $"DELETE FROM trial.benefits; DELETE FROM trial.uses; INSERT INTO trial.benefits (id, insurer_id, code, times, every_months, counting) VALUES ('{Guid.Empty}', '{Guid.Empty}', 'B', {times}, {months}, 'Pieces')");
            if (uses.Count > 0)
            {
                await RunAsync(connection, $"INSERT INTO trial.uses (member_id, insurer_id, benefit_code, service_date, units, claim_id, benefit_id) VALUES {values}");
            }

            var date = start.AddDays(random.Next(0, 1_200));
            var fullest = 0;
            for (var from = date.AddDays(-800); from <= date; from = from.AddDays(1))
            {
                if (from.AddMonths(months) > date)
                {
                    fullest = Math.Max(fullest, uses.Where(u => u.Date >= from && u.Date < from.AddMonths(months)).Sum(u => u.Units));
                }
            }

            var left = await RunAsync(connection, $"SELECT units_left FROM trial.room('{Guid.Empty}', '{Guid.Empty}', '{date:yyyy-MM-dd}', NULL, false)");
            Assert.True(Math.Max(times - fullest, 0) == (int)left!, $"{times} in {months} months, on {date}: {string.Join("; ", uses)} gave {left}, not {times - fullest}");
        }

        await transaction.RollbackAsync(Cancel);
    }

    [Fact]
    public async Task Member_reads_the_rules_without_prices_and_drafts_can_be_corrected()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await EyeDeskAsync(factory);
        var insurer = desk.Insurer;
        using var member = await MemberDesk.JoinAsync(factory, insurer);
        var cover = (await member.JsonAsync("/api/v1/my/coverage"))[0];
        var frame = cover.GetProperty("services").EnumerateArray().Single(s => Text(s, "category") == "Frames");
        Assert.Equal(("Frames", "50000.00", 1, 24, "No sunglasses"), (Text(frame, "benefit"), Text(frame, "amountLimit"),
            frame.GetProperty("times").GetInt32(), frame.GetProperty("everyMonths").GetInt32(), Text(frame, "exclusions")));
        Assert.DoesNotContain("35000", cover.GetRawText(), StringComparison.Ordinal);

        var draft = await insurer.AddAsync($"/api/v1/plans/{insurer.PlanId}/versions", new { startsOn = Today.AddDays(600), endsOn = Today.AddDays(700), annualLimit = "1.00" });
        var benefit = await insurer.AddAsync($"/api/v1/plan-versions/{draft}/benefits", new { code = "DROPS", name = "Drops" });
        var path = $"/api/v1/plan-versions/{draft}/benefits/{benefit}";
        var service = await insurer.AddAsync($"/api/v1/plan-versions/{draft}/services", Service("DROP", "10.00", "Medication", benefit));
        await insurer.ExpectAsync(HttpMethod.Delete, path, new { }, HttpStatusCode.UnprocessableEntity);
        await insurer.ExpectAsync(HttpMethod.Delete, $"/api/v1/plan-versions/{draft}/services/{service}", new { }, HttpStatusCode.NoContent);
        await insurer.AddAsync($"/api/v1/plan-versions/{draft}/services", Service("OTHER", "10.00", "Other", null));
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{draft}/publish", new { }, HttpStatusCode.UnprocessableEntity); // an empty benefit
        await insurer.ExpectAsync(HttpMethod.Delete, path, new { }, HttpStatusCode.NoContent);
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{draft}/services", Service("STEAL", "10.00", "Other",
            (Guid)(await OwnerAsync($"SELECT id FROM app.plan_benefits WHERE plan_version_id = '{insurer.VersionId}' AND code = 'FRAMES'"))!), HttpStatusCode.UnprocessableEntity);
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{insurer.VersionId}/benefits", new { code = "LATE", name = "Late" }, HttpStatusCode.UnprocessableEntity);
        using var refused = await desk.Reviewer.PostAsync($"/api/v1/plan-versions/{draft}/benefits", new { code = "MINE", name = "Mine" });
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    // ---------------------------------------------------------------- helpers

    private static object Service(string code, string price, string category, Guid? benefit, int percent = 10) =>
        new { code, description = $"Fictional {code}", isCovered = true, price, memberPercent = percent, waitingDays = 0, category, benefitId = benefit };

    /// <summary>An insurer whose plan has eye care benefits: frames 1 and lenses 2 in 24 months, investigations 46,500 in total.</summary>
    internal static Task<ClaimDesk> EyeDeskAsync(ApiFactory factory) => ClaimDesk.OpenAsync(factory, async insurer =>
    {
        var version = $"/api/v1/plan-versions/{insurer.VersionId}";
        var frames = await insurer.AddAsync($"{version}/benefits", new { code = "FRAMES", name = "Frames", amountLimit = "50000.00", times = 1, everyMonths = 24, exclusions = "No sunglasses" });
        var lenses = await insurer.AddAsync($"{version}/benefits", new { code = "LENSES", name = "Lenses", times = 2, everyMonths = 24 });
        var scans = await insurer.AddAsync($"{version}/benefits", new { code = "SCANS", name = "Investigations", amountLimit = "46500.00" });
        foreach (var service in new[] { Service("FRAME", "50000.00", "Frames", frames), Service("LENS", "20000.00", "Lenses", lenses),
            Service("OCT", "35000.00", "Investigation", scans), Service("FIELDS", "25000.00", "Investigation", scans, 0) })
        {
            await insurer.AddAsync($"{version}/services", service);
        }
    });

    internal static async Task<Guid> UnderReviewAsync(ClaimDesk desk, DateOnly date, params (string Code, int Quantity, string Price)[] lines)
    {
        var check = (await desk.Insurer.AnswerAsync(date, lines[0].Code)).GetProperty("checkId").GetGuid();
        using var response = await desk.CreateAsync(check, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/content", new { version = 1, note = (string?)null, lines = lines.Select(l => ClaimDesk.Line(l.Code, l.Price, l.Quantity)) });
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/submit", new { revision = 1 });
        await ClaimDesk.StepAsync(desk.Reviewer, id, "take");
        return id;
    }

    internal static async Task DecideAsync(SecureClient reviewer, Guid id, HttpStatusCode expected, params string[] allowed)
    {
        using var response = await ClaimDesk.DecideAsync(reviewer, id, "PriceAbovePlan", "A fictional reason.", allowed);
        Assert.True(expected == response.StatusCode, $"expected {expected}, got {response.StatusCode} {await response.Content.ReadAsStringAsync(Cancel)}");
    }

    private static async Task<JsonElement> LineAsync(SecureClient client, Guid id) =>
        (await client.JsonAsync($"/api/v1/claims/{id}")).GetProperty("revisions").EnumerateArray().Last().GetProperty("lines")[0];

    private static async Task<(long Count, decimal Amount)> UsesAsync(ClaimDesk desk)
    {
        await using var source = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = source.CreateCommand($"SELECT count(*), COALESCE(sum(amount), 0) FROM app.benefit_uses WHERE insurer_id = '{desk.Insurer.Organization.Id}' AND released_at IS NULL");
        await using var row = await command.ExecuteReaderAsync(Cancel);
        await row.ReadAsync(Cancel);
        return (row.GetInt64(0), row.GetDecimal(1));
    }

    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();

    /// <summary>Everything about a version except its IDs and dates.</summary>
    private static string Shape(JsonElement version)
    {
        var names = version.GetProperty("benefits").EnumerateArray().ToDictionary(b => Text(b, "id")!, b => Text(b, "code"));
        return string.Join('\n', version.GetProperty("benefits").EnumerateArray().Select(b => $"{b.GetProperty("code")} {b.GetProperty("name")} {b.GetProperty("amountLimit")} {b.GetProperty("times")} {b.GetProperty("everyMonths")} {b.GetProperty("exclusions")}")
            .Concat(version.GetProperty("services").EnumerateArray().Select(s => $"{s.GetProperty("code")} {s.GetProperty("price")} {s.GetProperty("memberPercent")} {s.GetProperty("memberFixed")} {s.GetProperty("category")} {(Text(s, "benefitId") is { } b ? names[b] : null)}")));
    }

    private static async Task<object?> OwnerAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(TestSettings.MigrationDatabase);
        await connection.OpenAsync(Cancel);
        return await RunAsync(connection, sql);
    }

    private static async Task<object?> RunAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync(Cancel);
    }

    private static async Task<string?> StateAsync(Func<Task> work)
    {
        try
        {
            await work();
            return null;
        }
        catch (PostgresException problem)
        {
            return problem.SqlState;
        }
    }
}
