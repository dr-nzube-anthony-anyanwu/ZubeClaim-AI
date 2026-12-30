using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ZubeClaim.Application.Intelligence;
using ZubeClaim.Domain.Intelligence;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Intelligence;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Intelligence;

public sealed class ClaimCheckTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Same_bill_twice_needs_an_answer_before_a_decision_and_the_computer_changes_nothing()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var first = await desk.SubmittedAsync();
        await CheckAsync(factory, first);
        Assert.Empty(Hints(await HintsAsync(desk.Reviewer, first))); // the first bill is fine

        var second = await desk.SubmittedAsync();
        var before = await ClaimAsync(desk.Reviewer, second);
        await CheckAsync(factory, second);
        Assert.Equal(before, await ClaimAsync(desk.Reviewer, second)); // the same state, version, decisions and history
        var hint = Assert.Single(Hints(await HintsAsync(desk.Reviewer, second)));
        Assert.Equal(("SameBillTwice", "Strong", first), (hint.GetProperty("kind").GetString(), hint.GetProperty("strength").GetString(), hint.GetProperty("relatedClaimId").GetGuid()));

        await ClaimDesk.StepAsync(desk.Reviewer, second, "take");
        using (var tooEarly = await ClaimDesk.DecideAsync(desk.Reviewer, second, "MeetsPlan", null, "15000.00"))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, tooEarly.StatusCode);
            Assert.Contains("closer look", await tooEarly.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        }

        var answer = $"/api/v1/claims/{second}/hints/{hint.GetProperty("id").GetGuid()}/answer";
        Assert.Equal(HttpStatusCode.Conflict, await SendAsync(desk.SecondReviewer, answer, new { isUseful = true, note = "Not my claim." }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await SendAsync(desk.Reviewer, answer, new { isUseful = false, note = "x" }));
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(desk.Reviewer, answer, new { isUseful = false, note = "Two eyes, two visits." }));
        Assert.Equal(HttpStatusCode.Conflict, await SendAsync(desk.Reviewer, answer, new { isUseful = true, note = "Changed my mind." }));
        using var decided = await ClaimDesk.DecideAsync(desk.Reviewer, second, "MeetsPlan", null, "15000.00"); // the person is free to approve
        Assert.Equal(HttpStatusCode.NoContent, decided.StatusCode);
        Assert.Equal("Approved", await ClaimDesk.StateAsync(desk.Clerk, second));

        var (auditorClient, _, _) = await new World(factory).StaffAsync(desk.Insurer.Organization, StaffRole.Auditor);
        using var auditor = auditorClient;
        Assert.Equal(1, MemberDesk.Tile(await auditor.JsonAsync("/api/v1/dashboard"), "HintsNotUseful").GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task New_check_is_ready_at_once_even_when_the_clock_jumps_back()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await desk.SubmittedAsync();
        await using var source = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = source.CreateCommand($"SELECT not_before < now() - interval '1 day' FROM app.claim_checks WHERE claim_id = '{id}'");
        Assert.True((bool)(await command.ExecuteScalarAsync(Cancel))!);
    }

    [Fact]
    public async Task Old_draft_that_is_sent_after_the_same_bill_is_noticed_too()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var old = await desk.DraftAsync();
        var newer = await desk.SubmittedAsync();
        await CheckAsync(factory, newer);
        Assert.Empty(Hints(await HintsAsync(desk.Reviewer, newer))); // a draft is the clinic's own business
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{old}/submit", new { revision = 1 });
        await CheckAsync(factory, old);
        var hint = Assert.Single(Hints(await HintsAsync(desk.Reviewer, old)));
        Assert.Equal(("SameBillTwice", newer), (hint.GetProperty("kind").GetString(), hint.GetProperty("relatedClaimId").GetGuid()));
    }

    [Fact]
    public async Task Hints_are_for_the_insurers_reviewers_and_auditors_only()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        factory.Reader.Answer = Read(new ReadValue(ValueName.MemberNumber, ValueStatus.Found, "SYN-SOMEONE-ELSE1", 1, "Member number: SYN-SOMEONE-ELSE1", 1));
        using var desk = await FinanceDesk.OpenAsync(factory);
        using var other = await ClaimDesk.OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Claims.Insurer);
        var id = await WithDocumentAsync(desk.Claims);
        await CheckAsync(factory, id);
        var path = $"/api/v1/claims/{id}/hints";

        var seen = await HintsAsync(desk.Claims.Reviewer, id);
        Assert.Equal("Strong", Assert.Single(Hints(seen)).GetProperty("strength").GetString());
        Assert.Contains("SYN-SOMEONE-ELSE1", seen.GetRawText(), StringComparison.Ordinal);
        var (auditorClient, _, _) = await new World(factory).StaffAsync(desk.Claims.Insurer.Organization, StaffRole.Auditor);
        using var auditor = auditorClient;
        var audited = await HintsAsync(auditor, id);
        Assert.Single(Hints(audited));
        Assert.DoesNotContain("SOMEONE-ELSE", audited.GetRawText(), StringComparison.Ordinal); // words from documents stay with the reviewers

        foreach (var client in new[] { desk.Claims.Clerk, desk.Claims.Insurer.Admin, desk.First, member })
        {
            Assert.Equal(HttpStatusCode.Forbidden, await client.StatusAsync(path));
        }

        Assert.Equal(HttpStatusCode.NotFound, await other.Reviewer.StatusAsync(path));
        foreach (var (client, own) in new[] { (desk.Claims.Clerk, $"/api/v1/claims/{id}"), (member, $"/api/v1/my/claims/{id}") })
        {
            var text = (await client.JsonAsync(own)).GetRawText();
            Assert.DoesNotContain("hint", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("SOMEONE-ELSE", text, StringComparison.Ordinal);
        }

        // Skipping our code changes nothing: the rows are invisible to the wrong people.
        foreach (var (client, organization) in new[] { (desk.Claims.Clerk, desk.Claims.Insurer.Clinic.Id), (desk.Claims.Insurer.Admin, desk.Claims.Insurer.Organization.Id), (other.Reviewer, other.Insurer.Organization.Id) })
        {
            var user = await MemberPortalTests.UserIdAsync(client);
            foreach (var table in new[] { "claim_hints", "claim_checks", "document_readings", "reading_values", "hint_reviews" })
            {
                Assert.Equal(0L, await MemberPortalTests.AskAsync(user, organization, $"SELECT count(*) FROM app.{table} WHERE EXISTS (SELECT FROM app.organizations)"));
            }
        }
    }

    [Fact]
    public async Task Another_insurers_claims_are_never_compared()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var one = await ClaimDesk.OpenAsync(factory);
        using var two = await ClaimDesk.OpenAsync(factory);
        await one.SubmittedAsync();
        var same = await two.SubmittedAsync(); // the same day, service and price at another insurer
        await CheckAsync(factory, same);
        Assert.Empty(Hints(await HintsAsync(two.Reviewer, same)));
        Assert.Equal(0, Assert.Single(factory.Reader.Seen).MemberClaimsLast30Days);
    }

    [Fact]
    public async Task Work_waits_while_the_reading_service_is_off_and_people_can_still_decide()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        factory.Reader.Score = null;
        var id = await WithDocumentAsync(desk);
        await CheckAsync(factory, id);
        var waiting = await HintsAsync(desk.Reviewer, id);
        Assert.Equal(("Waiting", 1), (waiting.GetProperty("state").GetString(), waiting.GetProperty("documentsWaiting").GetInt32()));

        factory.Reader.Score = new LearnedScore("test-model", 0.9, true, ["priceRatio"]);
        factory.Reader.Answer = Read(new ReadValue(ValueName.Total, ValueStatus.Found, "15000.00", 1, "Total: 15,000.00", 1));
        await ExecuteAsync($"UPDATE app.claim_checks SET not_before = 'epoch' WHERE claim_id = '{id}'");
        await CheckAsync(factory, id);
        var done = await HintsAsync(desk.Reviewer, id);
        Assert.Equal(("Done", 0), (done.GetProperty("state").GetString(), done.GetProperty("documentsWaiting").GetInt32()));
        var hint = Assert.Single(Hints(done));
        Assert.Equal(("UnusualPattern", "Notice"), (hint.GetProperty("kind").GetString(), hint.GetProperty("strength").GetString()));

        // The learned model alone never stops anybody.
        await ClaimDesk.StepAsync(desk.Reviewer, id, "take");
        using var decided = await ClaimDesk.DecideAsync(desk.Reviewer, id, "MeetsPlan", null, "15000.00");
        Assert.Equal(HttpStatusCode.NoContent, decided.StatusCode);
    }

    [Fact]
    public async Task Reviewer_corrects_a_value_and_both_versions_stay_visible()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        factory.Reader.Answer = Read(new ReadValue(ValueName.Total, ValueStatus.Found, "16000.00", 1, "Total: 16,000.00", 0.7));
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await WithDocumentAsync(desk);
        await CheckAsync(factory, id);
        var value = Value(await HintsAsync(desk.Reviewer, id));
        Assert.Equal(("Differs", "15000.00", "Total: 16,000.00", 1), (value.GetProperty("agreement").GetString(), value.GetProperty("claimed").GetString(),
            value.GetProperty("quote").GetString(), value.GetProperty("page").GetInt32()));

        var path = $"/api/v1/claims/{id}/readings/{value.GetProperty("id").GetGuid()}/correction";
        Assert.Equal(HttpStatusCode.Conflict, await SendAsync(desk.Reviewer, path, new { value = "15000.00" })); // take the claim first
        await ClaimDesk.StepAsync(desk.Reviewer, id, "take");
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(desk.Reviewer, path, new { value = "15000.00" }));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(desk.Clerk, path, new { value = "1" }));
        var corrected = Value(await HintsAsync(desk.Reviewer, id));
        Assert.Equal(("16000.00", "15000.00"), (corrected.GetProperty("value").GetString(), corrected.GetProperty("correction").GetString()));

        static JsonElement Value(JsonElement hints) => hints.GetProperty("readings")[0].GetProperty("values")[0];
    }

    [Fact]
    public async Task Work_is_done_once_survives_a_crash_and_stops_after_five_failures()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await desk.SubmittedAsync();
        var together = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => CheckAsync(factory, id)));
        Assert.Equal(1, together.Count(worked => worked));

        var crashed = await desk.SubmittedAsync();
        await using var worker = NpgsqlDataSource.Create(TestSettings.WorkerDatabase);
        var (check, lease) = await TakeAsync(worker, crashed);
        Assert.False(await CheckAsync(factory, crashed)); // somebody holds it
        await ExecuteAsync($"UPDATE app.claim_checks SET lease_until = now() - interval '1 hour' WHERE claim_id = '{crashed}'");
        await RefusedAsync(worker, "ZC003", $"SELECT app.worker_finish('{check}', '{lease}', 'Done')"); // too late
        Assert.True(await CheckAsync(factory, crashed));
        Assert.Equal("Done", (await HintsAsync(desk.Reviewer, crashed)).GetProperty("state").GetString());

        var failing = await desk.SubmittedAsync();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await ExecuteAsync($"UPDATE app.claim_checks SET not_before = 'epoch' WHERE claim_id = '{failing}'");
            var (c, l) = await TakeAsync(worker, failing);
            await RunAsync(worker, $"SELECT app.worker_finish('{c}', '{l}', 'Error')");
        }

        Assert.Equal("Failed", (await HintsAsync(desk.Reviewer, failing)).GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(desk.Clerk, $"/api/v1/claims/{failing}/hints/retry", new { }));
        Assert.Equal(HttpStatusCode.NoContent, await SendAsync(desk.Reviewer, $"/api/v1/claims/{failing}/hints/retry", new { }));
        Assert.True(await CheckAsync(factory, failing));
    }

    [Fact]
    public async Task Workers_account_can_do_its_five_jobs_and_nothing_else()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await WithDocumentAsync(desk);
        var other = await WithDocumentAsync(desk);
        await using var worker = NpgsqlDataSource.Create(TestSettings.WorkerDatabase);
        const string denied = PostgresErrorCodes.InsufficientPrivilege;
        foreach (var sql in new[]
        {
            "SELECT * FROM app.claims", $"UPDATE app.claims SET state = 'Approved' WHERE id = '{id}'", "INSERT INTO app.claim_decisions (id) VALUES (gen_random_uuid())",
            "SELECT * FROM app.claim_hints", "DELETE FROM app.claim_hints", "SELECT * FROM app.insured_members", "SELECT * FROM identity.users", "SELECT * FROM paysim.payments",
            "INSERT INTO app.hint_reviews (hint_id) VALUES (gen_random_uuid())", $"SELECT app.hint_claim('{id}')", $"SELECT app.appeal_my_claim('{id}', 1, 'reason')",
            "SELECT * FROM app.my_claims()", "SELECT app.join_as_member()", "SELECT * FROM app.access_requests", "SELECT * FROM app.access_request_list()", "SELECT app.refuse_access_request(gen_random_uuid(), 'Incomplete')", "SELECT app.retry_check(gen_random_uuid())", "SET ROLE zubeclaim_app", "CREATE TABLE app.x (id int)",
        })
        {
            await RefusedAsync(worker, denied, sql);
        }

        var (check, lease) = await TakeAsync(worker, id);
        await RefusedAsync(worker, "ZC003", $"SELECT app.worker_facts('{check}', gen_random_uuid())"); // someone else's work
        const string reading = """{"status":"Read","pages":1,"usedOcr":false,"readerVersion":"t","values":[]}""";
        var foreignDocument = await AskOwnerAsync($"SELECT id FROM app.claim_documents WHERE claim_id = '{other}'");
        await RefusedAsync(worker, "ZC003", $"SELECT app.worker_save_reading('{check}', '{lease}', '{foreignDocument}', '{reading}')");
        var document = await AskOwnerAsync($"SELECT id FROM app.claim_documents WHERE claim_id = '{id}'");
        foreach (var (table, call) in new[]
        {
            ("claim_hints_shape", $$"""SELECT app.worker_save_hints('{{check}}', '{{lease}}', 'v', '[{"kind":"Approve","strength":"Strong"}]')"""),
            ("claim_hints_shape", $$"""SELECT app.worker_save_hints('{{check}}', '{{lease}}', 'v', '[{"kind":"UnusualPattern","strength":"Strong"}]')"""),
            ("reading_values_shape", $$"""SELECT app.worker_save_reading('{{check}}', '{{lease}}', '{{document}}', '{"status":"Read","pages":1,"usedOcr":false,"readerVersion":"t","values":[{"position":1,"name":"Total","status":"Found","value":"1"}]}')"""),
        })
        {
            Assert.Equal(table, (await RefusedAsync(worker, PostgresErrorCodes.CheckViolation, call)).ConstraintName);
        }
    }

    [Fact]
    public async Task Database_itself_refuses_a_decision_while_a_strong_hint_waits()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        await desk.SubmittedAsync();
        var id = await desk.SubmittedAsync();
        await CheckAsync(factory, id);
        await ClaimDesk.StepAsync(desk.Reviewer, id, "take");
        var me = await MemberPortalTests.UserIdAsync(desk.Reviewer);
        await MemberPortalTests.RefusedAsync(me, desk.Insurer.Organization.Id, "ZC005", $"""
            INSERT INTO app.claim_decisions (id, claim_id, revision_id, round, outcome, reason, submitted, allowed, member_pays, insurer_pays, rule_version, needs_second_approval, decided_by, decided_at)
            SELECT gen_random_uuid(), '{id}', r.id, 1, 'Approved', 'MeetsPlan', 15000, 15000, 1500, 13500, 'x', false, '{me}', now() FROM app.claim_revisions r WHERE r.claim_id = '{id}'
            """);
    }

    private static async Task<bool> CheckAsync(ApiFactory factory, Guid claim) =>
        await factory.Services.GetRequiredService<ClaimChecker>().RunOneAsync(Cancel, claim);

    private static Task<JsonElement> HintsAsync(SecureClient client, Guid claim) => client.JsonAsync($"/api/v1/claims/{claim}/hints");

    private static async Task<string> ClaimAsync(SecureClient client, Guid claim) => (await client.JsonAsync($"/api/v1/claims/{claim}")).GetRawText();

    private static List<JsonElement> Hints(JsonElement answer) => [.. answer.GetProperty("hints").EnumerateArray()];

    private static Reading Read(ReadValue value) => new(ReadingStatus.Read, 1, false, "reader-1", [value]);

    private static async Task<Guid> WithDocumentAsync(ClaimDesk desk)
    {
        var id = await desk.DraftAsync();
        using var upload = await ClaimDesk.UploadAsync(desk.Clerk, id, ClaimDesk.Pdf);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/submit", new { revision = 1 });
        return id;
    }

    private static async Task<HttpStatusCode> SendAsync(SecureClient client, string path, object body)
    {
        using var response = await client.PostAsync(path, body);
        return response.StatusCode;
    }

    private static async Task<(Guid Check, Guid Lease)> TakeAsync(NpgsqlDataSource worker, Guid claim)
    {
        await using var command = worker.CreateCommand($"SELECT check_id, lease FROM app.worker_take('{claim}')");
        await using var row = await command.ExecuteReaderAsync(Cancel);
        Assert.True(await row.ReadAsync(Cancel));
        return (row.GetGuid(0), row.GetGuid(1));
    }

    private static async Task RunAsync(NpgsqlDataSource source, string sql)
    {
        await using var command = source.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    private static async Task<PostgresException> RefusedAsync(NpgsqlDataSource source, string expected, string sql)
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() => RunAsync(source, sql));
        Assert.True(error.SqlState == expected, $"{sql}: {error.SqlState} {error.MessageText}");
        return error;
    }

    private static async Task ExecuteAsync(string sql)
    {
        await using var owner = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await RunAsync(owner, sql);
    }

    private static async Task<object?> AskOwnerAsync(string sql)
    {
        await using var owner = NpgsqlDataSource.Create(TestSettings.MigrationDatabase);
        await using var command = owner.CreateCommand(sql);
        return await command.ExecuteScalarAsync(Cancel);
    }
}
