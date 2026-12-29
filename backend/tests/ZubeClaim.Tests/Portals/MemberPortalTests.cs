using System.Net;
using Npgsql;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Portals;

public sealed class MemberPortalTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public void Member_may_appeal_only_a_refusal_or_a_partial_approval() =>
        Assert.Equal([ClaimState.PartiallyApproved, ClaimState.Denied], Enum.GetValues<ClaimState>().Where(ClaimSteps.MemberMayAppeal));

    [Fact]
    public async Task New_member_joins_by_link_sets_up_two_steps_and_sees_own_coverage_without_prices()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        var token = await MemberDesk.InviteAsync(factory, insurer.Admin, insurer.MemberId, $"{Guid.NewGuid():N}@people.example");
        using var member = new SecureClient(factory);
        using (var joined = await member.PostAsync("/api/v1/auth/accept-invitation",
            new { token, displayName = "Fictional Member", password = "a long fictional phrase" }))
        {
            Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        }

        var me = await member.JsonAsync("/api/v1/me");
        Assert.True(me.GetProperty("isMember").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, await member.StatusAsync("/api/v1/my/coverage")); // a password alone is not enough
        Assert.Equal(HttpStatusCode.Forbidden, await member.StatusAsync("/api/v1/my/claims"));

        using var begun = await member.PostAsync("/api/v1/auth/two-steps/begin", new { password = "a long fictional phrase" });
        var secret = System.Text.Json.JsonDocument.Parse(await begun.Content.ReadAsStringAsync(Cancel)).RootElement.GetProperty("secret").GetString()!;
        using var finished = await member.PostAsync("/api/v1/auth/two-steps/finish", new { code = World.Code(secret) });
        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);

        var coverage = Assert.Single((await member.JsonAsync("/api/v1/my/coverage")).EnumerateArray());
        Assert.Equal(insurer.MemberNumber, coverage.GetProperty("memberNumber").GetString());
        Assert.Equal(("500000.00", "0.00", 3), (coverage.GetProperty("annualLimit").GetString(), coverage.GetProperty("used").GetString(), coverage.GetProperty("services").GetArrayLength()));
        Assert.DoesNotContain("price", coverage.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("250000", coverage.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nobody_else_reaches_a_members_claim()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var neighbourId = await desk.Insurer.AddAsync("/api/v1/insured-members",
            new { memberNumber = $"SYN-{Guid.NewGuid():N}"[..20], displayName = "Fictional Neighbour", dateOfBirth = "1990-01-01" });
        using var neighbour = await MemberDesk.JoinAsync(factory, desk.Insurer, neighbourId);
        using var otherInsurer = await Insurer.CreateAsync(factory);
        using var stranger = await MemberDesk.JoinAsync(factory, otherInsurer);

        var draft = await desk.DraftAsync();
        Assert.Equal(HttpStatusCode.NotFound, await member.StatusAsync($"/api/v1/my/claims/{draft}")); // drafts belong to the clinic
        var id = await desk.UnderReviewAsync();
        using (var decided = await ClaimDesk.DecideAsync(desk.Reviewer, id, "ServiceNotCovered", "Not covered by this plan.", "0.00"))
        {
            Assert.Equal(HttpStatusCode.NoContent, decided.StatusCode);
        }

        Assert.Equal(1, (await member.JsonAsync("/api/v1/my/claims")).GetArrayLength());
        foreach (var outsider in new[] { neighbour, stranger, desk.Reviewer, desk.Insurer.Admin })
        {
            Assert.Equal(0, (await outsider.JsonAsync("/api/v1/my/claims")).GetArrayLength());
            Assert.Equal(HttpStatusCode.NotFound, await outsider.StatusAsync($"/api/v1/my/claims/{id}"));
            Assert.Equal(HttpStatusCode.NotFound, await MemberDesk.AppealAsync(outsider, id, 4));
        }

        // The member has no way into staff pages, even for their own claim.
        foreach (var path in new[] { "/api/v1/claims", $"/api/v1/claims/{id}", "/api/v1/dashboard", "/api/v1/audit", "/api/v1/plans", "/api/v1/settlements", "/api/v1/platform", "/api/v1/notices" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await member.StatusAsync(path));
        }

        Assert.Equal("Denied", await ClaimDesk.StateAsync(desk.Clerk, id));
    }

    [Fact]
    public async Task Internal_steps_names_and_documents_never_reach_the_member()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Claims.Insurer);
        var id = await desk.Claims.DraftAsync(ClaimDesk.Line(quantity: 20));
        using (var upload = await ClaimDesk.UploadAsync(desk.Claims.Clerk, id, ClaimDesk.Pdf, "private-report.pdf"))
        {
            Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        }

        await ClaimDesk.ExpectAsync(desk.Claims.Clerk, $"{id}/submit", new { revision = 1 });
        await ClaimDesk.StepAsync(desk.Claims.Reviewer, id, "take");
        using var decided = await ClaimDesk.DecideAsync(desk.Claims.Reviewer, id, "MeetsPlan", null, "300000.00");
        Assert.Equal("AwaitingSecondApproval", await ClaimDesk.StateAsync(desk.Claims.Reviewer, id));

        var waiting = await member.JsonAsync($"/api/v1/my/claims/{id}");
        Assert.Equal("UnderReview", waiting.GetProperty("claim").GetProperty("state").GetString());
        Assert.Equal(0, waiting.GetProperty("decisions").GetArrayLength());
        Assert.DoesNotContain("270000", waiting.GetRawText(), StringComparison.Ordinal);
        // The amount set aside would also give the hidden decision away.
        Assert.Equal("0.00", (await member.JsonAsync("/api/v1/my/coverage"))[0].GetProperty("used").GetString());

        await ClaimDesk.ExpectAsync(desk.Claims.SecondReviewer, $"{id}/confirm",
            new { version = await ClaimDesk.VersionAsync(desk.Claims.SecondReviewer, id), agreed = true, note = "An internal remark." });
        Assert.Equal("270000.00", (await member.JsonAsync("/api/v1/my/coverage"))[0].GetProperty("used").GetString());
        await FinanceDesk.StepAsync(desk.Second, await desk.PreparedAsync(id), "authorize");
        var paid = await member.JsonAsync($"/api/v1/my/claims/{id}");
        Assert.Equal(["Submitted", "UnderReview", "Approved", "SettlementPending", "Settled"],
            paid.GetProperty("steps").EnumerateArray().Select(s => s.GetProperty("state").GetString()));
        Assert.Equal("270000.00", Assert.Single(paid.GetProperty("payments").EnumerateArray()).GetProperty("amount").GetString());
        foreach (var hidden in new[] { "AwaitingSecondApproval", "internal remark", "SIMULATED-", "private-report", "Fictional Person", "assigned", "actor" })
        {
            Assert.DoesNotContain(hidden, paid.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Member_can_appeal_after_the_clinic_accepted_and_the_new_decision_must_be_accepted_again()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Claims.Insurer);
        var id = await desk.Claims.UnderReviewAsync(ClaimDesk.Line(price: "20000.00"));
        Assert.Equal(HttpStatusCode.Conflict, await MemberDesk.AppealAsync(member, id)); // nothing to appeal yet
        using var first = await ClaimDesk.DecideAsync(desk.Claims.Reviewer, id, "PriceAbovePlan", "Above the plan's price.", "10000.00");
        await ClaimDesk.StepAsync(desk.Claims.Clerk, id, "accept");
        Assert.Equal(1, (await desk.First.JsonAsync("/api/v1/settlements/payable")).GetArrayLength());

        var version = (await member.JsonAsync($"/api/v1/my/claims/{id}")).GetProperty("claim").GetProperty("version").GetInt32();
        var together = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => MemberDesk.AppealAsync(member, id, version)));
        Assert.Equal(1, together.Count(s => s is HttpStatusCode.NoContent));
        Assert.Equal(4, together.Count(s => s is HttpStatusCode.Conflict));

        Assert.Equal(0, (await desk.First.JsonAsync("/api/v1/settlements/payable")).GetArrayLength());
        var seen = (await desk.Claims.Clerk.JsonAsync($"/api/v1/claims/{id}"));
        Assert.False(seen.GetProperty("isAccepted").GetBoolean());
        var step = seen.GetProperty("history").EnumerateArray().Last();
        Assert.Equal(("AppealPending", true, false), (step.GetProperty("state").GetString(), step.GetProperty("byMember").GetBoolean(), step.GetProperty("byUs").GetBoolean()));
        await ClaimDesk.StepAsync(desk.Claims.Reviewer, id, "take", HttpStatusCode.UnprocessableEntity);
        await ClaimDesk.StepAsync(desk.Claims.SecondReviewer, id, "take");
        using var second = await ClaimDesk.DecideAsync(desk.Claims.SecondReviewer, id, "PriceAbovePlan", "Above the plan's price.", "15000.00");
        Assert.Equal(0, (await desk.First.JsonAsync("/api/v1/settlements/payable")).GetArrayLength()); // the old acceptance does not count

        await ClaimDesk.StepAsync(desk.Claims.Clerk, id, "accept");
        await desk.PreparedAsync(id);
        Assert.Equal(HttpStatusCode.Conflict, await MemberDesk.AppealAsync(member, id)); // payment has started
    }

    [Fact]
    public async Task History_keeps_its_order_when_the_computers_clock_jumps_back()
    {
        var clock = new MovableClock();
        await using var factory = new ApiFactory { RealDatabase = true, Clock = clock };
        using var desk = await ClaimDesk.OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var id = await desk.SubmittedAsync();
        clock.Advance(TimeSpan.FromSeconds(-20));
        await ClaimDesk.StepAsync(desk.Reviewer, id, "take");
        await ClaimDesk.StepAsync(desk.Reviewer, id, "ask");
        Assert.Equal(["Draft", "Submitted", "UnderReview", "NeedsInformation"], States(await desk.Clerk.JsonAsync($"/api/v1/claims/{id}"), "history"));
        Assert.Equal(["Submitted", "UnderReview", "NeedsInformation"], States(await member.JsonAsync($"/api/v1/my/claims/{id}"), "steps"));

        static string?[] States(System.Text.Json.JsonElement claim, string list) =>
            [.. claim.GetProperty(list).EnumerateArray().Select(s => s.GetProperty("state").GetString())];
    }

    [Fact]
    public async Task Invitation_works_once_for_one_email_and_only_the_newest_counts()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        var world = new World(factory);
        var person = await world.PersonAsync(twoSteps: true);
        using var right = await world.SignedInAsync(person);
        using var wrong = await world.SignedInAsync(await world.PersonAsync(twoSteps: true));

        var older = await MemberDesk.InviteAsync(factory, insurer.Admin, insurer.MemberId, person.Email);
        var newest = await MemberDesk.InviteAsync(factory, insurer.Admin, insurer.MemberId, person.Email);
        Assert.Equal(HttpStatusCode.NotFound, await MemberDesk.AcceptAsync(right, older));
        using (var other = await wrong.PostAsync("/api/v1/auth/accept-invitation", new { token = newest }))
        {
            Assert.Contains("sign-in", await other.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        }

        Assert.Equal(0, (await wrong.JsonAsync("/api/v1/my/coverage")).GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, await MemberDesk.AcceptAsync(right, newest));
        Assert.Equal(HttpStatusCode.NotFound, await MemberDesk.AcceptAsync(right, newest));
        Assert.Equal(1, (await right.JsonAsync("/api/v1/my/coverage")).GetArrayLength());

        // Ending the access works at once, and old links stay dead.
        var account = $"/api/v1/insured-members/{insurer.MemberId}/account";
        await insurer.ExpectAsync(HttpMethod.Post, account, new { email = "someone@people.example" }, HttpStatusCode.UnprocessableEntity);
        await insurer.ExpectAsync(HttpMethod.Delete, account, new { }, HttpStatusCode.NoContent);
        Assert.Equal(0, (await right.JsonAsync("/api/v1/my/coverage")).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, await MemberDesk.AcceptAsync(right, older));

        await using (var database = World.SetupDatabase())
        {
            var late = await MemberDesk.InviteAsync(factory, insurer.Admin, insurer.MemberId, person.Email);
            await ExecuteAsync(TestSettings.MigrationDatabase, $"UPDATE app.member_invitations SET expires_at = now() - interval '1 second' WHERE member_id = '{insurer.MemberId}'");
            Assert.Equal(HttpStatusCode.NotFound, await MemberDesk.AcceptAsync(right, late));
        }
    }

    [Fact]
    public async Task Only_the_members_own_insurer_administrator_can_invite()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        using var other = await Insurer.CreateAsync(factory);
        var account = $"/api/v1/insured-members/{desk.Insurer.MemberId}/account";
        foreach (var (client, expected) in new[] { (other.Admin, HttpStatusCode.NotFound), (desk.Reviewer, HttpStatusCode.Forbidden), (desk.Clerk, HttpStatusCode.Forbidden) })
        {
            using var invited = await client.PostAsync(account, new { email = "someone@people.example" });
            using var removed = await client.SendAsync(HttpMethod.Delete, account);
            Assert.Equal((expected, expected), (invited.StatusCode, removed.StatusCode));
        }
    }

    [Fact]
    public async Task Database_refuses_shortcuts_even_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var id = await desk.UnderReviewAsync();
        var me = await UserIdAsync(member);
        var clerk = await UserIdAsync(desk.Clerk);
        var admin = await UserIdAsync(desk.Insurer.Admin);
        var insurer = desk.Insurer.Organization.Id;

        // The working tables look empty to a member; only the prepared views answer, and only about their own claim.
        foreach (var table in new[] { "claims", "claim_revisions", "claim_lines", "claim_documents", "claim_decisions", "claim_events", "settlements", "insured_members", "enrollments", "benefit_reservations", "decision_confirmations" })
        {
            Assert.Equal(0L, await AskAsync(me, null, $"SELECT count(*) FROM app.{table}"));
        }

        Assert.Equal(1L, await AskAsync(me, null, $"SELECT count(*) FROM app.my_claim_lines('{id}')"));
        foreach (var view in new[] { "my_claim_lines", "my_claim_decisions", "my_claim_payments", "my_claim_steps" })
        {
            Assert.Equal(0L, await AskAsync(admin, insurer, $"SELECT count(*) FROM app.{view}('{id}')"));
        }

        const string denied = PostgresErrorCodes.InsufficientPrivilege;
        // Nobody connects a person to a record by hand, not even the administrator.
        await RefusedAsync(admin, insurer, denied, $"UPDATE app.insured_members SET user_id = '{admin}' WHERE id = '{desk.Insurer.MemberId}'");
        Assert.Equal(0L, await AskAsync(me, null, "WITH x AS (UPDATE app.insured_members SET user_id = NULL RETURNING 1) SELECT count(*) FROM x"));
        // A claim under review cannot be appealed, and staff cannot write history in the member's name.
        await RefusedAsync(me, null, "ZC003", $"SELECT app.appeal_my_claim('{id}', 3, 'A fictional reason.')");
        await RefusedAsync(clerk, desk.Insurer.Clinic.Id, denied,
            $"INSERT INTO app.claim_events (id, claim_id, \"to\", revision, actor_id, by_member, at) VALUES (gen_random_uuid(), '{id}', 'AppealPending', 1, '{clerk}', true, now())");
        Assert.Equal(false, await AskAsync(admin, insurer, $"SELECT app.appeal_my_claim('{id}', 3, 'A fictional reason.')"));
    }

    internal static async Task<Guid> UserIdAsync(SecureClient client)
    {
        var email = (await client.JsonAsync("/api/v1/me")).GetProperty("email").GetString()!;
        await using var source = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = source.CreateCommand("SELECT id FROM identity.users WHERE email = $1");
        command.Parameters.AddWithValue(email);
        return (Guid)(await command.ExecuteScalarAsync(Cancel))!;
    }

    internal static async Task RefusedAsync(Guid user, Guid? organization, string expected, string sql) =>
        Assert.Equal(expected, (await Assert.ThrowsAsync<PostgresException>(() => AskAsync(user, organization, sql))).SqlState);

    internal static async Task<object?> AskAsync(Guid user, Guid? organization, string sql)
    {
        await using var connection = new NpgsqlConnection(TestSettings.AppDatabase);
        await connection.OpenAsync(Cancel);
        await using var transaction = await connection.BeginTransactionAsync(Cancel);
        await using var identity = new NpgsqlCommand("SELECT set_config('app.user_id', $1, true), set_config('app.org_id', $2, true)", connection);
        identity.Parameters.AddWithValue(user.ToString());
        identity.Parameters.AddWithValue(organization?.ToString() ?? string.Empty);
        await identity.ExecuteNonQueryAsync(Cancel);
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync(Cancel);
    }

    private static async Task ExecuteAsync(string database, string sql)
    {
        await using var source = NpgsqlDataSource.Create(database);
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(Cancel);
    }
}
