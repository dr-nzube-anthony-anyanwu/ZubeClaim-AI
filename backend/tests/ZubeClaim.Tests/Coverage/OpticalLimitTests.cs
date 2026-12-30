using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;
using static ZubeClaim.Tests.Support.OpticalDesk;

namespace ZubeClaim.Tests.Coverage;

/// <summary>Optical limits through the API and the real database (ADR-036).</summary>
public sealed class OpticalLimitTests
{
    private const HttpStatusCode Ok = HttpStatusCode.NoContent;
    private const HttpStatusCode Rule = HttpStatusCode.UnprocessableEntity;
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private static readonly DateOnly Today = Insurer.Today;
    private static readonly string[] Invented = ["NEVER-WAS"];

    [Fact]
    public async Task Every_page_gives_the_same_numbers_for_nested_limits()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        using var clinic = (await new World(factory).StaffAsync(desk.Insurer.Clinic, StaffRole.ProviderAdmin)).Client;
        var glasses = await SentAsync(desk, Today, null, new("FRAME"), new("LENS-SV", 2)); // 38,000 in total
        Assert.Equal(["5000.00", "0.00"], await DecideAsSuggestedAsync(desk, glasses));
        var decision = (await desk.Clerk.JsonAsync($"/api/v1/claims/{glasses}")).GetProperty("decisions")[0];
        Assert.Equal(("38000.00", "5000.00"), (Text(decision, "submitted"), Text(decision, "insurerPays")));
        Assert.Equal((0, 2, 0m, 10_000m), await LeftAsync(desk)); // the frame is used; the lenses were the patient's own

        // 10,000 are left for the eye test of 12,000: before care, in the overview, for the reviewer and for the patient.
        var check = await desk.Insurer.AnswerAsync(service: "EYETEST");
        Assert.Equal(("Covered", true), (Text(check, "outcome"), check.GetProperty("isPartlyUsed").GetBoolean()));
        Assert.Equal("BenefitUsedUp", Text(await desk.Insurer.AnswerAsync(service: "LENS-SV"), "reason"));
        using var opened = await clinic.PostAsync("/api/v1/eligibility/benefits", new { insurerId = desk.Insurer.Organization.Id, memberNumber = desk.Insurer.MemberNumber, dateOfBirth = desk.Insurer.BirthDate, serviceDate = Today });
        var services = (await opened.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("services").EnumerateArray().ToDictionary(s => Text(s, "code")!);
        Assert.Equal(("10000.00", "0.00", "10000.00"), (Text(services["EYETEST"].GetProperty("benefit"), "amountLeft"), Text(services["FRAME"].GetProperty("benefit"), "amountLeft"),
            Text(services["FRAME"].GetProperty("benefit").GetProperty("larger"), "amountLeft")));
        var test = await SentAsync(desk, Today, null, new Item("EYETEST"));
        var line = (await LinesAsync(desk.Reviewer, test))[0];
        Assert.Equal(("10000.00", "10000.00"), (Text(line, "suggested"), Text(line.GetProperty("benefit"), "amountLeft")));
        var mine = (await member.JsonAsync("/api/v1/my/coverage"))[0].GetProperty("benefits").EnumerateArray().ToDictionary(b => Text(b, "name")!);
        Assert.Equal(("10000.00", "0.00", 0, 2, "Eye care"), (Text(mine["Eye care"], "amountLeft"), Text(mine["Glasses"], "amountLeft"),
            mine["Glasses"].GetProperty("framesLeft").GetInt32(), mine["Glasses"].GetProperty("lensesLeft").GetInt32(), Text(mine["Glasses"], "larger")));
        Assert.Equal(Today.AddMonths(24).ToString("yyyy-MM-dd", null), Text(mine["Glasses"], "freeAgainOn"));

        Assert.Equal(Rule, await DecideAsync(desk, test, "10000.01"));
        await DecideAsSuggestedAsync(desk, test);
        Assert.Equal((0, 2, 0m, 0m), await LeftAsync(desk));
    }

    [Fact]
    public async Task Parts_add_up_across_claims_and_clinics_and_come_back_with_an_appeal_and_a_reversal()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory, "500000.00", "500000.00");
        using var other = await OtherClinicAsync(factory, desk);
        var pile = await SentAsync(desk, Today, null, new("FRAME", 5), new("LENS-SV", 10)); // five pairs on one claim
        Assert.Equal(["20000.00", "18000.00"], await SuggestedAsync(desk, pile));
        Assert.Equal(Rule, await DecideAsync(desk, pile, "20000.01", "18000.00"));
        Assert.Equal(Ok, await DecideAsync(desk, pile, "20000.00", "9000.00"));
        Assert.Equal((0, 1), ((await LeftAsync(desk)).Frames, (await LeftAsync(desk)).Lenses));

        // One pair split over two clinics is still one pair.
        var rest = await SentAsync(desk, Today.AddDays(-3), other, new("FRAME"), new("LENS-PROG", 2), new("COATING", 2), new("SPECS"));
        Assert.Equal(["0.00", "18000.00", "6000.00", "0.00"], await SuggestedAsync(desk, rest));
        Assert.Equal(Rule, await DecideAsync(desk, rest, "0.00", "0.00", "3000.00", "0.00")); // a coating without a lens
        await DecideAsSuggestedAsync(desk, rest);
        Assert.Equal((0, 0), ((await LeftAsync(desk)).Frames, (await LeftAsync(desk)).Lenses));

        // Another reviewer refuses the first claim after an appeal: its frame and lens are free again.
        await ClaimDesk.StepAsync(desk.Clerk, pile, "appeal");
        await ClaimDesk.StepAsync(desk.SecondReviewer, pile, "take");
        using (var refused = await ClaimDesk.DecideAsync(desk.SecondReviewer, pile, "Other", "A fictional reason.", "0.00", "0.00"))
        {
            Assert.Equal(Ok, refused.StatusCode);
        }

        Assert.Equal((1, 1), ((await LeftAsync(desk)).Frames, (await LeftAsync(desk)).Lenses));
        await ClaimDesk.ExpectAsync(other, $"{rest}/accept", new { version = await ClaimDesk.VersionAsync(other, rest) });
        using var finance = await FinanceDesk.OpenAsync(factory, desk);
        var payment = await finance.PreparedAsync(rest);
        Assert.Equal("Paid", await FinanceDesk.StepAsync(finance.Second, payment, "authorize"));
        Assert.Equal(1, (await LeftAsync(desk)).Lenses);
        using var reversal = await finance.First.PostAsync($"/api/v1/settlements/{payment}/reverse", new { reason = "Paid by mistake." });
        var back = (await reversal.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
        Assert.Equal("Paid", await FinanceDesk.StepAsync(finance.Second, back, "authorize"));
        Assert.Equal((1, 2, 500_000m, 500_000m), await LeftAsync(desk));
    }

    [Fact]
    public async Task Two_clinics_at_the_same_moment_cannot_both_take_the_last_of_it()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory, "500000.00", "500000.00");
        using var other = await OtherClinicAsync(factory, desk);
        var claims = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            claims.Add(await SentAsync(desk, Today.AddDays(-i), null, new("FRAME"), new("LENS-SV", 2)));
            claims.Add(await SentAsync(desk, Today.AddDays(-i), other, new("FRAME"), new("LENS-PROG", 2)));
        }

        var results = await Task.WhenAll(claims.Select(async (id, i) =>
        {
            using var response = await ClaimDesk.DecideAsync(desk.Reviewer, id, "MeetsPlan", null, "20000.00", i % 2 == 0 ? "18000.00" : "36000.00");
            return response.StatusCode;
        }));
        Assert.Equal((1, 5), (results.Count(r => r is Ok), results.Count(r => r is Rule)));
        Assert.Equal((0, 0), ((await LeftAsync(desk)).Frames, (await LeftAsync(desk)).Lenses));

        // The larger limit alone: two different benefits below it, each small enough by itself.
        using var narrow = await OpenAsync(factory, "9000.00", "15000.00");
        using var second = await OtherClinicAsync(factory, narrow);
        var lens = await SentAsync(narrow, Today, null, new Item("LENS-SV"));
        var test = await SentAsync(narrow, Today, second, new Item("EYETEST"));
        var both = await Task.WhenAll(DecideAsync(narrow, lens, "9000.00"), DecideAsync(narrow, test, "12000.00"));
        Assert.Equal((1, 1), (both.Count(r => r is Ok), both.Count(r => r is Rule)));
    }

    [Fact]
    public async Task Money_and_parts_run_on_across_a_renewal_and_a_new_name_must_say_what_it_continues()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        var insurer = desk.Insurer;
        await DecideAsSuggestedAsync(desk, await SentAsync(desk, Today, null, new("FRAME"), new("LENS-SV", 2)));

        // A copy: the glasses' 24 months run on, the eye care limit of the plan period starts again, as the insurer wrote it.
        var copied = await insurer.AddAsync($"/api/v1/plans/{insurer.PlanId}/versions", new { startsOn = Today.AddDays(151), endsOn = Today.AddDays(500), annualLimit = "400000.00" });
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{copied}/copy", new { fromVersionId = insurer.VersionId }, Ok);
        Assert.Equal(0, (await insurer.Admin.JsonAsync($"/api/v1/plan-versions/{copied}/restarts")).GetArrayLength());
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{copied}/publish", new { }, Ok);
        Assert.Equal((0, 2, 0m, 15_000m), await LeftAsync(desk, Today.AddDays(200), version: copied));
        Assert.Equal((0, 0m), (await Part(Today.AddMonths(24).AddDays(-1)), (await LeftAsync(desk, Today.AddMonths(24).AddDays(-1), version: copied)).Glasses));
        Assert.Equal((1, 5_000m), (await Part(Today.AddMonths(24)), (await LeftAsync(desk, Today.AddMonths(24), version: copied)).Glasses));
        async Task<int?> Part(DateOnly date) => (await LeftAsync(desk, date, version: copied)).Frames;

        // Another name: publishing stops and says why, until it continues the old one or the restart is accepted on purpose.
        var renamed = await insurer.AddAsync($"/api/v1/plans/{insurer.PlanId}/versions", new { startsOn = Today.AddDays(501), endsOn = Today.AddDays(800), annualLimit = "400000.00" });
        await FillAsync(insurer, renamed, "5000.00", "15000.00", 1, 24, 0, "OPTICAL", continuesEyeCare: true);
        Assert.True((await insurer.Admin.JsonAsync($"/api/v1/plan-versions/{renamed}/restarts")).GetArrayLength() > 1);
        using (var stopped = await insurer.Admin.PostAsync($"/api/v1/plan-versions/{renamed}/publish", new { }))
        {
            Assert.Equal(Rule, stopped.StatusCode);
            Assert.Contains("Earlier use of", await stopped.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        }

        using (var invented = await insurer.Admin.PostAsync($"/api/v1/plan-versions/{renamed}/benefits", new { code = "NEW", name = "New", amountLimit = "1.00", continues = Invented }))
        {
            Assert.Equal(Rule, invented.StatusCode);
        }

        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{renamed}/publish", new { acceptRestarts = true }, Ok);
        Assert.Equal((1, 2), ((await LeftAsync(desk, Today.AddDays(600), version: renamed, code: "OPTICAL")).Frames, (await LeftAsync(desk, Today.AddDays(600), version: renamed, code: "OPTICAL")).Lenses));
        Assert.Contains((await insurer.Admin.JsonAsync("/api/v1/audit")).EnumerateArray(), a => Text(a, "action") == "plan.restart_accepted");
    }

    [Fact]
    public async Task A_continued_name_keeps_the_use_and_a_new_larger_limit_starts_on_its_first_day()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory, async i =>
        {
            // Before: only a simple benefit, counted in pieces, without a larger limit.
            var old = await i.AddAsync($"/api/v1/plan-versions/{i.VersionId}/benefits", new { code = "FRAMES", name = "Frames", amountLimit = "50000.00", times = 1, everyMonths = 24 });
            await i.AddAsync($"/api/v1/plan-versions/{i.VersionId}/services", new { code = "FRAME", description = "Fictional FRAME", isCovered = true, price = "20000.00", memberPercent = 0, waitingDays = 0, category = "Frames", benefitId = old });
        });
        var insurer = desk.Insurer;
        await DecideAsSuggestedAsync(desk, await SentAsync(desk, Today, null, new Item("FRAME")));

        var next = await insurer.AddAsync($"/api/v1/plans/{insurer.PlanId}/versions", new { startsOn = Today.AddDays(151), endsOn = Today.AddDays(500), annualLimit = "400000.00" });
        await FillAsync(insurer, next, "5000.00", "15000.00", 1, 24, 0, continues: ["FRAMES"]);
        Assert.Equal(0, (await insurer.Admin.JsonAsync($"/api/v1/plan-versions/{next}/restarts")).GetArrayLength());
        await insurer.ExpectAsync(HttpMethod.Post, $"/api/v1/plan-versions/{next}/publish", new { }, Ok);

        // The earlier frame counts as a frame and its money counts; the new larger limit is untouched, because it did not exist then.
        Assert.Equal((0, 2, 0m, 15_000m), await LeftAsync(desk, Today.AddDays(200), version: next));
        var eyeCare = (await insurer.Admin.JsonAsync("/api/v1/plans"))[0].GetProperty("versions").EnumerateArray().Single(v => Text(v, "id") == next.ToString())
            .GetProperty("benefits").EnumerateArray().Single(b => Text(b, "code") == "EYE-CARE");
        Assert.Equal(Today.AddDays(151).ToString("yyyy-MM-dd", null), Text(eyeCare, "countsFrom"));
    }

    [Fact]
    public async Task Approvals_set_parts_aside_and_the_eye_decides_what_they_fit()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        async Task<HttpStatusCode> Ask(params (string Eye, int Quantity)[] eyes)
        {
            using var response = await RequestAsync(eyes);
            return response.StatusCode;
        }

        async Task<HttpResponseMessage> RequestAsync((string Eye, int Quantity)[] eyes)
        {
            var token = Text(await desk.Clerk.JsonAsync("/api/v1/auth/csrf"), "token");
            using var request = new HttpRequestMessage(HttpMethod.Post, AuthorizationDesk.Root)
            {
                Content = JsonContent.Create(new { eligibilityCheckId = await desk.CheckAsync(), reason = "A fictional reason.", services = eyes.Select(e => new { serviceCode = "OCT", quantity = e.Quantity, unitPrice = "10000.00", eye = e.Eye }) }),
            };
            request.Headers.Add("X-CSRF-TOKEN", token);
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
            return await desk.Clerk.Http.SendAsync(request, Cancel);
        }

        async Task<Guid> Approve(params (string Eye, int Quantity)[] eyes)
        {
            using var response = await RequestAsync(eyes);
            var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
            await AuthorizationDesk.StepAsync(desk.Reviewer, id, "take");
            await AuthorizationDesk.DecideAsync(desk.Reviewer, id, Ok, [.. eyes.Select(e => $"{e.Quantity * 10000}.00")]);
            return id;
        }

        Assert.Equal((Rule, Rule, Rule), (await Ask(("NotStated", 1)), await Ask(("Both", 1), ("Left", 1)), await Ask(("Right", 1), ("Right", 1))));
        var right = await Approve(("Right", 1));
        var left = await DraftAsync(desk, Today, null, new Item("OCT", Eye: "Left"));
        Assert.Equal(Ok, await AuthorizationDesk.UseAsync(desk.Clerk, left, right));
        Assert.Equal("OCT", (await desk.Clerk.JsonAsync($"/api/v1/claims/{left}")).GetProperty("authorization").GetProperty("missing")[0].GetString());
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{left}/submit", new { revision = 1 });
        await ClaimDesk.StepAsync(desk.Reviewer, left, "take");
        Assert.Equal(["0.00"], await SuggestedAsync(desk, left));
        Assert.Equal(Rule, await DecideAsync(desk, left, "0.01"));

        // One approval for both eyes may be used eye by eye, but not for more pieces than agreed.
        var both = await Approve(("Both", 2));
        var seen = (await AuthorizationDesk.ReadAsync(desk.Reviewer, both)).GetProperty("overlaps").EnumerateArray().Select(o => Text(o, "otherRequest")).ToList();
        Assert.Equal([right.ToString()], seen); // a person should look: the right eye was approved before
        Assert.Equal(0, (await AuthorizationDesk.ReadAsync(desk.Clerk, both)).GetProperty("overlaps").GetArrayLength());
        var eyes = await DraftAsync(desk, Today, null, new("OCT", Eye: "Right"), new("OCT", 2, Eye: "Left"));
        Assert.Equal(Ok, await AuthorizationDesk.UseAsync(desk.Clerk, eyes, both));
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{eyes}/submit", new { revision = 1 });
        await ClaimDesk.StepAsync(desk.Reviewer, eyes, "take");
        Assert.Equal(["10000.00", "10000.00"], await SuggestedAsync(desk, eyes));
        Assert.Equal(Rule, await DecideAsync(desk, eyes, "10000.00", "20000.00"));
        Assert.Equal(Ok, await DecideAsync(desk, eyes, "10000.00", "10000.00"));

        // A claim must name the eye when the plan asks, and names it once.
        var unnamed = await DraftAsync(desk, Today, null, new Item("OCT"));
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{unnamed}/submit", new { revision = 1 }, Rule);
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{unnamed}/content", new { version = await ClaimDesk.VersionAsync(desk.Clerk, unnamed), lines = new[] { new Item("OCT", Eye: "Left").Line, new Item("OCT", Eye: "Left").Line } }, Rule);
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{unnamed}/content", new { version = await ClaimDesk.VersionAsync(desk.Clerk, unnamed), lines = new[] { new { serviceCode = "OCT", description = "Scan", quantity = 1, unitPrice = "1.00", eye = "Third" } } }, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Parts_set_aside_count_until_the_approval_ends()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory, async i =>
        {
            var pair = await i.AddAsync($"/api/v1/plan-versions/{i.VersionId}/benefits", new { code = "GLASSES", name = "Glasses", amountLimit = "100000.00", times = 1, everyMonths = 24, counting = "Pairs" });
            foreach (var (code, part) in new[] { ("LENS", "Lens"), ("BASIC", "Lens") })
            {
                await i.AddAsync($"/api/v1/plan-versions/{i.VersionId}/services", new { code, description = $"Fictional {code}", isCovered = true, price = "20000.00", memberPercent = 10, waitingDays = 0, benefitId = pair, part, needsAuthorization = code == "LENS" });
            }
        });
        async Task<int?> Lenses(bool clinic = false) => (await LeftAsync(desk, forClinic: clinic)).Lenses;
        var approved = await AuthorizationDesk.ApprovedAsync(desk, quantity: 2);
        Assert.Equal((0, 0), (await Lenses(), await Lenses(true)));
        var basic = await SentAsync(desk, Today, null, new Item("BASIC", Price: "20000.00"));
        Assert.Equal(Rule, await DecideAsync(desk, basic, "20000.00"));
        await AuthorizationDesk.StepAsync(desk.Clerk, approved, "cancel");
        Assert.Equal(2, await Lenses());

        var second = await AuthorizationDesk.ApprovedAsync(desk);
        Assert.Equal(1, await Lenses());
        var claim = await AuthorizationDesk.ClaimAsync(desk, Today, ("LENS", 2, "20000.00"));
        Assert.Equal(Ok, await AuthorizationDesk.UseAsync(desk.Clerk, claim, second));
        await AuthorizationDesk.SendAsync(desk, claim);
        Assert.Equal(["20000.00"], await DecideAsSuggestedAsync(desk, claim));
        Assert.Equal(1, await Lenses()); // the claim took the place of what was set aside

        await AuthorizationDesk.ApprovedAsync(desk);
        Assert.Equal(0, await Lenses());
        await AuthorizationDesk.OwnerAsync($"UPDATE app.authorization_holds SET held_until = '{Today.AddDays(-1):yyyy-MM-dd}' WHERE member_id = '{desk.Insurer.MemberId}' AND kept_by IS NULL");
        Assert.Equal(1, await Lenses()); // its time is over
    }

    [Fact]
    public async Task Database_keeps_the_optical_rules_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory, "500000.00", "500000.00");
        var (reviewer, insurer) = (await MemberPortalTests.UserIdAsync(desk.Reviewer), desk.Insurer.Organization.Id);
        var pairs = await SentAsync(desk, Today, null, new Item("FRAME", 2));
        var coating = await SentAsync(desk, Today, null, new Item("COATING"));
        Assert.Equal("ZC006", await DirectAsync(desk, pairs, reviewer, 40000)); // two frames
        Assert.Equal("ZC003", await DirectAsync(desk, coating, reviewer, 3000)); // an extra without a lens, found when the transaction ends
        var withLens = await SentAsync(desk, Today, null, new("COATING"), new("LENS-SV"));
        Assert.Equal("ZC003", await DirectAsync(desk, withLens, reviewer, 3000, 0)); // the lens is there, but refused
        Assert.Null(await DirectAsync(desk, withLens, reviewer, 3000, 9000)); // the order of the lines does not matter
        Assert.Null(await DirectAsync(desk, pairs, reviewer, 20000));

        foreach (var sql in new[] { "UPDATE app.benefit_uses SET frames = 0", "UPDATE app.claim_lines SET eye = 'Left'", $"SELECT * FROM app.limit_room('{Guid.Empty}', '{Guid.Empty}', now()::date, NULL, false)" })
        {
            await MemberPortalTests.RefusedAsync(reviewer, insurer, Npgsql.PostgresErrorCodes.InsufficientPrivilege, sql);
        }

        // A draft that breaks the rules cannot be saved, not even by the owner of the tables.
        var draft = await desk.Insurer.AddAsync($"/api/v1/plans/{desk.Insurer.PlanId}/versions", new { startsOn = Today.AddDays(600), endsOn = Today.AddDays(700), annualLimit = "1.00" });
        await FillAsync(desk.Insurer, draft, "1.00", "1.00", 1, 24, 0, continuesEyeCare: true);
        foreach (var (sql, state) in new[]
        {
            ("SET larger_id = id WHERE code = 'EYE-CARE'", "ZC003,23514"), ("SET times = 1, every_months = 1 WHERE code = 'EYE-CARE'", "23514"), ("SET times = NULL, every_months = NULL WHERE code = 'GLASSES'", "23514"),
            ("SET continues = ARRAY['GLASSES'] WHERE code = 'GLASSES'", "23514"),
        })
        {
            var refused = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => AuthorizationDesk.OwnerAsync($"UPDATE app.plan_benefits {sql} AND plan_version_id = '{draft}'"));
            Assert.Contains(refused.SqlState, state, StringComparison.Ordinal);
        }

        var stranger = await new World(factory).PersonAsync();
        var otherInsurer = await World.OrganizationAsync(OrganizationType.Insurer);
        await World.JoinAsync(stranger, otherInsurer, StaffRole.ClaimsReviewer);
        foreach (var from in new[] { "plan_benefits", "benefit_uses", $"claim_benefits('{pairs}')", $"claim_eyes_missing('{pairs}')" })
        {
            Assert.Equal(0L, await MemberPortalTests.AskAsync(stranger.UserId, otherInsurer.Id, $"SELECT count(*) FROM app.{from}"));
        }

        using var notAdmin = await desk.Reviewer.PostAsync($"/api/v1/plan-versions/{draft}/publish", new { acceptRestarts = true });
        Assert.Equal(HttpStatusCode.Forbidden, notAdmin.StatusCode);
    }

    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();

    /// <summary>Writes a decision with the API's database account, past our program, and says how the database answered.</summary>
    private static async Task<string?> DirectAsync(ClaimDesk desk, Guid claim, Guid reviewer, params int[] amounts)
    {
        var allowed = amounts.Sum();
        var lines = (await AuthorizationDesk.OwnerAsync($"SELECT string_agg(l.id::text, ',' ORDER BY l.position) FROM app.claim_lines l JOIN app.claim_revisions r ON r.id = l.revision_id WHERE r.claim_id = '{claim}'"))!.ToString()!.Split(',');
        var revision = await AuthorizationDesk.OwnerAsync($"SELECT id FROM app.claim_revisions WHERE claim_id = '{claim}'");
        await using var connection = new Npgsql.NpgsqlConnection(TestSettings.AppDatabase);
        await connection.OpenAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        async Task Run(string sql)
        {
            await using var command = new Npgsql.NpgsqlCommand(sql, connection);
            await command.ExecuteNonQueryAsync(Cancel);
        }

        var decision = Guid.NewGuid();
        await Run($"SELECT set_config('app.user_id', '{reviewer}', true), set_config('app.org_id', '{desk.Insurer.Organization.Id}', true)");
        await Run($"""
            INSERT INTO app.claim_decisions (id, claim_id, revision_id, round, outcome, reason, note, submitted, allowed, member_pays, insurer_pays, rule_version, needs_second_approval, decided_by, decided_at)
              VALUES ('{decision}', '{claim}', '{revision}', 1, 'Approved', 'MeetsPlan', 'x', {allowed}, {allowed}, 0, {allowed}, 't', false, '{reviewer}', now())
            """);
        try
        {
            foreach (var (line, amount) in lines.Zip(amounts))
            {
                await Run($"INSERT INTO app.claim_decision_lines (id, decision_id, line_id, finding, allowed, member_pays, insurer_pays) VALUES (gen_random_uuid(), '{decision}', '{line}', 'None', {amount}, 0, {amount})");
            }

            await Run("SET CONSTRAINTS ALL IMMEDIATE");
            return null;
        }
        catch (Npgsql.PostgresException problem)
        {
            return problem.SqlState;
        }
    }
}
