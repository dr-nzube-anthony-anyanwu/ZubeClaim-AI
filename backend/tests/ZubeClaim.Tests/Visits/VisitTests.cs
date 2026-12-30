using System.Net;
using System.Text.Json;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;
using static ZubeClaim.Tests.Support.AuthorizationDesk;
using V = ZubeClaim.Tests.Support.VisitDesk;

namespace ZubeClaim.Tests.Visits;

/// <summary>One day of care through the API and the real database (ADR-037).</summary>
public sealed class VisitTests
{
    private const HttpStatusCode Ok = HttpStatusCode.NoContent, Conflict = HttpStatusCode.Conflict, Rule = HttpStatusCode.UnprocessableEntity;
    private static readonly DateOnly Today = Insurer.Today;
    private static readonly V.Line Consult = new("CONSULT", 1, "15000.00"), Lens = new("LENS", 1, "20000.00"), Laser = new("LASER", 1, "100000.00");

    [Fact]
    public async Task From_check_to_paid_claim_nothing_is_typed_twice_and_two_authorizations_join_one_claim()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await AuthorizationDesk.OpenAsync(factory);
        var visit = await V.OpenedAsync(desk);
        Assert.Equal(Ok, await V.TryFillAsync(desk.Clerk, visit, "ZC-Fictional Family Clinic", Today.AddDays(-2), null, Consult, Lens));
        var lens = await V.ApprovedAsync(desk, visit, "20000.00", 1);
        var claim = await V.ClaimAsync(desk.Clerk, visit);
        Assert.Equal([("CONSULT", "15000.00", null), ("LENS", "20000.00", lens.ToString())], await V.LinesAsync(desk.Clerk, claim));

        // The doctor orders more. The same visit asks again, and the same claim takes it over.
        await V.FillAsync(desk.Clerk, visit, Consult, Lens, Laser);
        var laser = await V.ApprovedAsync(desk, visit, "100000.00", 2);
        Assert.Equal(claim, await V.ClaimAsync(desk.Clerk, visit)); // pressing the button again changes nothing
        Assert.Equal(2, (await V.LinesAsync(desk.Clerk, claim)).Count);
        Assert.Equal(claim, await V.ClaimAsync(desk.Clerk, visit, again: true));
        Assert.Equal([("CONSULT", "15000.00", null), ("LENS", "20000.00", lens.ToString()), ("LASER", "100000.00", laser.ToString())], await V.LinesAsync(desk.Clerk, claim));
        var seen = await desk.Clerk.JsonAsync($"/api/v1/claims/{claim}");
        Assert.Equal((2, 0, 0), (Count(seen, "linked"), Count(seen, "missing"), Count(seen, "choose")));
        Assert.Contains("Referred by ZC-Fictional Family Clinic on", seen.GetProperty("revisions")[0].GetProperty("note").GetString(), StringComparison.Ordinal);

        await SendAsync(desk, claim);
        Assert.Equal((2, 0, 0, 392_000m), await CountedAsync(desk) with { LensesLeft = 0 }); // 500,000 minus 18,000 and 90,000 set aside
        var sent = await V.ReadAsync(desk.Clerk, visit);
        Assert.Equal(("Sent", false, claim.ToString()), (Text(sent, "state"), sent.GetProperty("isUsable").GetBoolean(), Text(sent.GetProperty("claim"), "id")));
        Assert.Equal((Conflict, Conflict, Conflict), (await V.TryFillAsync(desk.Clerk, visit, lines: [Consult]), await V.StepAsync(desk.Clerk, visit, "close"), await V.TryClaimAsync(desk.Clerk, visit, again: true)));

        using (var decided = await ClaimDesk.DecideAsync(desk.Reviewer, claim, "MeetsPlan", null, "15000.00", "20000.00", "100000.00"))
        {
            Assert.Equal(Ok, decided.StatusCode);
        }

        var (holds, uses, _, year) = await CountedAsync(desk);
        Assert.Equal((0, 1, 378_500m), (holds, uses, year)); // both holds were replaced by the decision; nothing counts twice
        using var finance = await FinanceDesk.OpenAsync(factory, desk);
        Assert.Equal("Paid", await FinanceDesk.StepAsync(finance.Second, await finance.PreparedAsync(claim), "authorize"));
    }

    [Fact]
    public async Task Two_authorizations_for_the_same_service_are_never_guessed_between()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await AuthorizationDesk.OpenAsync(factory);
        var (first, second) = (await ApprovedAsync(desk), await ApprovedAsync(desk));
        var claim = await ClaimAsync(desk, Today, ("LENS", 1, "20000.00"), ("LENS", 1, "20000.00"));
        Assert.Equal((Ok, Ok), (await UseAsync(desk.Clerk, claim, first), await UseAsync(desk.Clerk, claim, second)));
        var seen = await desk.Clerk.JsonAsync($"/api/v1/claims/{claim}");
        Assert.Equal((2, 0, 1), (Count(seen, "linked"), Count(seen, "missing"), Count(seen, "choose")));

        async Task<HttpStatusCode> Choose(params Guid?[] chosen)
        {
            using var response = await desk.Clerk.PostAsync($"/api/v1/claims/{claim}/content", new
            {
                version = await ClaimDesk.VersionAsync(desk.Clerk, claim), note = (string?)null,
                lines = chosen.Select(a => new { serviceCode = "LENS", description = "Lens", quantity = 1, unitPrice = "20000.00", authorizationId = a }),
            });
            return response.StatusCode;
        }

        Assert.Equal((Rule, Rule), (await Choose(Guid.NewGuid(), first), await Choose(await RequestedAsync(desk), first))); // only a linked one
        Assert.Equal(Ok, await Choose(first, first)); // twice the same: together no more than was agreed
        await SendAsync(desk, claim);
        Assert.Equal(["20000.00", "0.00"], await OpticalDesk.SuggestedAsync(desk, claim));
        Assert.Equal(Rule, await OpticalDesk.DecideAsync(desk, claim, "20000.00", "20000.00"));
        await ClaimDesk.StepAsync(desk.Reviewer, claim, "ask");
        Assert.Equal(Ok, await Choose(second, first));
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{claim}/submit", new { revision = 2 });
        await ClaimDesk.StepAsync(desk.Reviewer, claim, "take");
        Assert.Equal(["20000.00", "20000.00"], await OpticalDesk.SuggestedAsync(desk, claim));
        Assert.Equal([second.ToString(), first.ToString()], (await V.LinesAsync(desk.Reviewer, claim)).Select(l => l.Authorization));
        Assert.Equal(Ok, await OpticalDesk.DecideAsync(desk, claim, "20000.00", "20000.00"));
        Assert.Equal((0, 2, 0, 464_000m), await CountedAsync(desk));
    }

    [Fact]
    public async Task People_at_the_same_moment_get_one_visit_and_one_claim()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await AuthorizationDesk.OpenAsync(factory);
        using var colleague = (await new World(factory).StaffAsync(desk.Insurer.Clinic, StaffRole.ProviderClerk)).Client;
        SecureClient[] both = [desk.Clerk, colleague];
        Guid[] checks = [await CheckAsync(desk), await CheckAsync(desk)];
        var visits = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => V.OpenAsync(both[i % 2], checks[i % 2])));
        var visit = Assert.Single(visits.Distinct());
        await V.FillAsync(desk.Clerk, visit, Lens);
        var approved = await V.ApprovedAsync(desk, visit, "20000.00", 0);
        Assert.Single((await Task.WhenAll(Enumerable.Range(0, 6).Select(i => V.ClaimAsync(both[i % 2], visit)))).Distinct());

        // The authorization of the visit belongs to its claim. Another claim cannot have it, also not at the same moment.
        var others = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            others.Add(await AuthorizationDesk.ClaimAsync(desk, Today, ("LENS", 1, "20000.00")));
        }

        Assert.All(await Task.WhenAll(others.Select((c, i) => UseAsync(both[i % 2], c, approved))), r => Assert.Equal(Conflict, r));
        var stale = (await V.ReadAsync(desk.Clerk, visit)).GetProperty("version").GetInt32();
        var saved = await Task.WhenAll(both.Select(c => V.TryFillAsync(c, visit, version: stale, lines: [Lens, Consult])));
        Assert.Equal([Ok, Conflict], saved.Order()); // the second one must look again first
    }

    [Fact]
    public async Task Nobody_but_the_clinic_sees_a_visit()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await AuthorizationDesk.OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        using var otherClinic = await OpticalDesk.OtherClinicAsync(factory, desk);
        using var operatorClient = (await new World(factory).StaffAsync(await World.OrganizationAsync(OrganizationType.Platform), StaffRole.PlatformOperator)).Client;
        var visit = await V.OpenedAsync(desk, null, Lens);
        var check = await CheckAsync(desk);
        foreach (var path in new[] { $"{V.Root}/{visit}", $"{V.Root}/{visit}/services" })
        {
            Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(otherClinic, path));
            foreach (var client in new[] { desk.Reviewer, desk.Insurer.Admin, operatorClient, member })
            {
                Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(client, path));
                Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(client, V.Root));
            }
        }

        Assert.Equal(0, (await otherClinic.JsonAsync(V.Root)).GetArrayLength());
        foreach (var (step, body) in new (string, object)[] { ("content", new { version = 2, lines = Array.Empty<object>() }), ("check", new { version = 2 }), ("claim", new { again = false }), ("close", new { version = 2 }) })
        {
            using var response = await otherClinic.PostAsync($"{V.Root}/{visit}/{step}", body);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        using (var stolen = await otherClinic.PostAsync(V.Root, new { eligibilityCheckId = check }))
        {
            Assert.Equal(HttpStatusCode.NotFound, stolen.StatusCode); // another clinic's coverage check opens nothing
        }

        // The insurer learns only what is asked or claimed, and the patient list of services names no prices.
        var asked = await V.ApprovedAsync(desk, visit, "20000.00", 0);
        Assert.DoesNotContain("visit", (await ReadAsync(desk.Reviewer, asked)).GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("price", (await desk.Clerk.JsonAsync($"{V.Root}/{visit}/services")).GetRawText(), StringComparison.OrdinalIgnoreCase);
        var claim = await V.ClaimAsync(desk.Clerk, visit);
        await SendAsync(desk, claim);
        Assert.Equal(JsonValueKind.Null, (await desk.Reviewer.JsonAsync($"/api/v1/claims/{claim}")).GetProperty("visitId").ValueKind);
    }

    [Fact]
    public async Task Visit_does_not_show_that_a_second_reviewer_is_asked()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await AuthorizationDesk.OpenAsync(factory);
        var visit = await V.OpenedAsync(desk, null, new V.Line("LASER", 1, "300000.00"));
        using (var asked = await V.AskAsync(desk.Clerk, visit, Guid.NewGuid(), null, 0))
        {
            Assert.Equal(HttpStatusCode.Created, asked.StatusCode);
        }

        var id = (await V.ReadAsync(desk.Clerk, visit)).GetProperty("requests")[0].GetProperty("id").GetGuid();
        await StepAsync(desk.Reviewer, id, "take");
        var before = (await V.ReadAsync(desk.Clerk, visit)).GetRawText();
        await DecideAsync(desk.Reviewer, id, Ok, "300000.00");
        Assert.Equal("AwaitingSecondApproval", await StateAsync(desk.Reviewer, id));
        Assert.Equal(before, (await V.ReadAsync(desk.Clerk, visit)).GetRawText());
        await StepAsync(desk.SecondReviewer, id, "confirm");
        Assert.Equal("Approved", Text((await V.ReadAsync(desk.Clerk, visit)).GetProperty("requests")[0], "state"));
    }

    [Fact]
    public async Task Cover_is_asked_again_without_typing_and_the_patient_sees_it()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await AuthorizationDesk.OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var visit = await V.OpenedAsync(desk, null, Lens);
        await OwnerAsync($"UPDATE app.eligibility_checks SET expires_at = now() - interval '1 minute' WHERE provider_id = '{desk.Insurer.Clinic.Id}'");
        using (var late = await V.AskAsync(desk.Clerk, visit, Guid.NewGuid(), null, 0))
        {
            Assert.Equal((Rule, Rule), (late.StatusCode, await V.TryClaimAsync(desk.Clerk, visit)));
        }

        var before = (await member.JsonAsync("/api/v1/my/cover-checks")).GetArrayLength();
        Assert.Equal(HttpStatusCode.OK, await V.StepAsync(desk.Clerk, visit, "check"));
        Assert.Equal(before + 1, (await member.JsonAsync("/api/v1/my/cover-checks")).GetArrayLength());
        Assert.Equal(HttpStatusCode.Created, await V.TryClaimAsync(desk.Clerk, visit));

        // A contract that ended gives no answer, and a changed plan needs a new visit.
        await OwnerAsync($"UPDATE app.provider_contracts SET ends_on = app.today() - 1 WHERE provider_id = '{desk.Insurer.Clinic.Id}'");
        Assert.Equal(HttpStatusCode.Forbidden, await V.StepAsync(desk.Clerk, visit, "check"));
        await OwnerAsync($"UPDATE app.provider_contracts SET ends_on = NULL WHERE provider_id = '{desk.Insurer.Clinic.Id}'");
        await OwnerAsync($"UPDATE app.enrollments SET ends_on = app.today() - 1 WHERE id = '{desk.Insurer.EnrollmentId}'");
        Assert.Equal(Rule, await V.StepAsync(desk.Clerk, visit, "check"));
    }

    [Fact]
    public async Task Visit_ends_after_fourteen_days_and_does_not_leave_a_benefit_blocked()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await AuthorizationDesk.OpenAsync(factory);
        var visit = await V.OpenedAsync(desk, null, Lens);
        var asked = await V.ApprovedAsync(desk, visit, "20000.00", 0);
        var dropped = await V.ClaimAsync(desk.Clerk, visit);
        await StepAsync(desk.Clerk, asked, "cancel", Conflict); // the draft uses it
        await ClaimDesk.StepAsync(desk.Clerk, dropped, "cancel"); // and gives it back
        Assert.Equal((Conflict, 1), (await V.StepAsync(desk.Clerk, visit, "close"), (await CountedAsync(desk)).Holds));
        await StepAsync(desk.Clerk, asked, "cancel");
        var claim = await V.ClaimAsync(desk.Clerk, visit);
        Assert.Equal(Conflict, await V.StepAsync(desk.Clerk, visit, "close"));
        await ClaimDesk.StepAsync(desk.Clerk, claim, "cancel");
        Assert.NotEqual(claim, await V.ClaimAsync(desk.Clerk, visit)); // a cancelled draft makes room for another
        await ClaimDesk.StepAsync(desk.Clerk, (await V.ReadAsync(desk.Clerk, visit)).GetProperty("claim").GetProperty("id").GetGuid(), "cancel");
        Assert.Equal((Ok, Conflict), (await V.StepAsync(desk.Clerk, visit, "close"), await V.TryFillAsync(desk.Clerk, visit, lines: [Lens])));
        var next = await V.OpenedAsync(desk, null, Lens);
        Assert.NotEqual(visit, next);

        await OwnerAsync($"ALTER TABLE app.visits DISABLE TRIGGER guard_visit; UPDATE app.visits SET service_date = app.today() - 15 WHERE id = '{next}'; ALTER TABLE app.visits ENABLE TRIGGER guard_visit");
        Assert.Equal((Conflict, Conflict, Conflict), (await V.TryFillAsync(desk.Clerk, next, lines: [Consult]), await V.TryClaimAsync(desk.Clerk, next), await V.StepAsync(desk.Clerk, next, "check")));
        using var old = await desk.Clerk.PostAsync(V.Root, new { eligibilityCheckId = await CheckAsync(desk, Today.AddDays(-15)) });
        Assert.Equal(Rule, old.StatusCode);
    }

    [Fact]
    public async Task Only_sensible_content_is_kept()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory, i => OpticalDesk.FillAsync(i, i.VersionId, "60000.00", "100000.00", 1, 24, 0));
        var visit = await V.OpenAsync(desk.Clerk, await desk.CheckAsync());
        foreach (var bad in new V.Line[][] { [new("UNKNOWN", 1, "1.00")], [new("OCT", 1, "10000.00")], [new("OCT", 1, "10000.00", "Left"), new("OCT", 1, "10000.00", "Left")] })
        {
            Assert.Equal(Rule, await V.TryFillAsync(desk.Clerk, visit, lines: bad));
        }

        Assert.Equal(Rule, await V.TryFillAsync(desk.Clerk, visit, "Somebody", null, null, new V.Line("FRAME", 1, "20000.00")));
        Assert.Equal(Rule, await V.TryClaimAsync(desk.Clerk, visit)); // nothing in it yet
        await V.FillAsync(desk.Clerk, visit, new("OCT", 1, "10000.00", "Left"), new("OCT", 1, "10000.00", "Right"), new("FRAME", 1, "20000.00"));
        var key = Guid.NewGuid();
        using var first = await V.AskAsync(desk.Clerk, visit, key, null, 0, 1);
        using var same = await V.AskAsync(desk.Clerk, visit, key, null, 0, 1);
        using var needless = await V.AskAsync(desk.Clerk, visit, Guid.NewGuid(), null, 2);
        Assert.Equal((HttpStatusCode.Created, first.Headers.Location, Rule), (first.StatusCode, same.Headers.Location, needless.StatusCode));
        Assert.Equal(2, (await V.ReadAsync(desk.Clerk, visit)).GetProperty("requests")[0].GetProperty("lineIds").GetArrayLength());
    }

    [Fact]
    public async Task Database_keeps_the_rules_of_visits_and_links_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await AuthorizationDesk.OpenAsync(factory);
        using var otherClinic = await OpticalDesk.OtherClinicAsync(factory, desk);
        var (clinic, insurer) = (desk.Insurer.Clinic.Id, desk.Insurer.Organization.Id);
        var (clerk, reviewer) = (await MemberPortalTests.UserIdAsync(desk.Clerk), await MemberPortalTests.UserIdAsync(desk.Reviewer));
        var visit = await V.OpenedAsync(desk, null, Lens);
        var approved = await V.ApprovedAsync(desk, visit, "20000.00", 0);
        var claim = await V.ClaimAsync(desk.Clerk, visit);
        var second = await ClaimAsync(desk, Today, ("LENS", 1, "20000.00"));
        var yesterday = await ClaimAsync(desk, Today.AddDays(-1), ("LENS", 1, "20000.00"));
        var spare = await ApprovedAsync(desk); // good from today, not for yesterday
        const string bump = "version = version + 1";
        string Link(Guid to, Guid what) => $"INSERT INTO app.claim_authorizations (id, claim_id, authorization_id, linked_at) VALUES (gen_random_uuid(), '{to}', '{what}', now())";
        foreach (var (state, sql) in new[]
        {
            ("42501", "DELETE FROM app.visits"), ("42501", $"UPDATE app.visits SET member_id = gen_random_uuid() WHERE id = '{visit}'"), ("42501", $"UPDATE app.visits SET service_date = app.today() WHERE id = '{visit}'"),
            ("42501", "UPDATE app.visit_lines SET unit_price = 1"), ("42501", "DELETE FROM app.claim_authorizations"), ("42501", $"UPDATE app.claims SET visit_id = NULL WHERE id = '{claim}'"),
            ("42501", $"SELECT * FROM app.line_authorization('{Guid.Empty}')"),
            ("ZC003", $"UPDATE app.visits SET state = 'Sent', {bump} WHERE id = '{visit}'"), ("ZC003", $"UPDATE app.visits SET state = 'Closed', {bump} WHERE id = '{visit}'"),
            ("ZC003", $"UPDATE app.visits SET eligibility_check_id = (SELECT c.eligibility_check_id FROM app.claims c WHERE c.id = '{yesterday}'), {bump} WHERE id = '{visit}'"),
            ("ZC003", $"INSERT INTO app.visit_lines SELECT gen_random_uuid(), visit_id, 9, 'LENS', 'Another name', 1, 1, 1, 'NotStated' FROM app.visit_lines WHERE visit_id = '{visit}'"),
            ("23514", $"INSERT INTO app.visit_lines SELECT gen_random_uuid(), visit_id, 9, service_code, description, 2, 10, 10, 'NotStated' FROM app.visit_lines WHERE visit_id = '{visit}'"),
            ("ZC003", $"""
                INSERT INTO app.claims (id, provider_id, insurer_id, member_id, enrollment_id, eligibility_check_id, creation_key, service_date, state, current_revision, version, created_by, created_at, visit_id)
                  SELECT gen_random_uuid(), provider_id, insurer_id, member_id, enrollment_id, eligibility_check_id, gen_random_uuid(), service_date, 'Draft', 1, 1, '{clerk}', now(), '{visit}' FROM app.claims WHERE id = '{yesterday}'
                """), // a claim of another day
            ("23505", Link(second, approved)), ("ZC003", Link(yesterday, spare)), ("ZC003", $"UPDATE app.claim_authorizations SET ended_at = NULL WHERE authorization_id = '{approved}'"),
        })
        {
            await MemberPortalTests.RefusedAsync(clerk, clinic, state, sql);
        }

        // Another clinic and the insurer see nothing and can add nothing.
        var (stranger, elsewhere) = (await MemberPortalTests.UserIdAsync(otherClinic), Guid.Parse((await otherClinic.JsonAsync("/api/v1/me")).GetProperty("organization").GetProperty("id").GetString()!));
        foreach (var (who, where) in new[] { (stranger, elsewhere), (reviewer, insurer) })
        {
            foreach (var from in new[] { "visits", "visit_lines", "claim_authorizations", "visit_labels()", $"visit_services('{visit}')", $"visit_coverage('{visit}')", $"claim_authorized('{claim}')" })
            {
                Assert.Equal(0L, await MemberPortalTests.AskAsync(who, where, $"SELECT count(*) FROM app.{from}"));
            }

            await MemberPortalTests.RefusedAsync(who, where, "ZC003", $"INSERT INTO app.visit_lines VALUES (gen_random_uuid(), '{visit}', 9, 'LENS', 'Fictional LENS', 1, 1, 1, 'NotStated')");
            await MemberPortalTests.RefusedAsync(who, where, "ZC003", Link(second, approved));
        }

        await SendAsync(desk, claim);
        await MemberPortalTests.RefusedAsync(clerk, clinic, "ZC003", $"UPDATE app.claim_authorizations SET ended_at = now() WHERE claim_id = '{claim}'");
        await MemberPortalTests.RefusedAsync(clerk, clinic, "ZC003", $"DELETE FROM app.visit_lines WHERE visit_id = '{visit}'");
        await MemberPortalTests.RefusedAsync(clerk, clinic, "ZC003", $"UPDATE app.visits SET state = 'Open', {bump} WHERE id = '{visit}'");
    }

    private static int Count(JsonElement claim, string list) => claim.GetProperty("authorization").GetProperty(list).GetArrayLength();
    private static string? Text(JsonElement element, string name) => element.GetProperty(name).GetString();

    private static async Task<HttpStatusCode> StatusAsync(SecureClient client, string path)
    {
        using var response = await client.Http.GetAsync(path, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }
}
