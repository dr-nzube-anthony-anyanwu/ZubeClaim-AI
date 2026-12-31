using System.Net;
using System.Text.Json;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Tenancy;

/// <summary>Front desk, insurance desk and billing (ADR-040, TR-90, TR-91, TR-107 and TR-108).</summary>
public sealed class DutyTests
{
    private const string Work = "/api/v1/work";
    private static readonly string[] Secrets = ["fictional reason for care", "Secret note", "Secret answer", "secret-report", "Secret decision", "Secret agent", "DEMO-AUTH-"];
    private static readonly string[] FrontOnly = ["FrontDesk"];
    private static readonly string[] DeskOnly = ["InsuranceDesk"];
    private static readonly string[] DeskAndBilling = ["InsuranceDesk", "Billing"];
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>A clinic with one of everything, full of words that only the insurance desk may read.</summary>
    private sealed record Clinic(ClaimDesk Desk, Guid Visit, Guid Request, Guid Approved, Guid Claim, Guid Document, Guid Outside, Guid File);

    private static async Task<Clinic> FullClinicAsync(ApiFactory factory)
    {
        var desk = await AuthorizationDesk.OpenAsync(factory);
        var request = await AuthorizationDesk.RequestedAsync(desk);
        var file = (await WaitingDesk.UploadAsync(desk.Clerk, request, null, "secret-report.pdf")).File.GetProperty("id").GetGuid();
        var visit = await VisitDesk.OpenedAsync(desk, null, new VisitDesk.Line("LENS", 1, "20000.00"));
        var approved = await VisitDesk.ApprovedAsync(desk, visit, "20000.00", 0);
        var claim = await desk.DraftAsync(ClaimDesk.Line(price: "20000.00"));
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{claim}/content", new { version = await ClaimDesk.VersionAsync(desk.Clerk, claim), note = "Secret note about the patient.", lines = new[] { ClaimDesk.Line(price: "20000.00") } });
        var document = (await ClaimDesk.UploadedAsync(desk.Clerk, claim, null, "secret-report.pdf")).GetProperty("id").GetGuid();
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{claim}/submit", new { revision = 1 });
        await ClaimDesk.StepAsync(desk.Reviewer, claim, "take");
        using (var decided = await ClaimDesk.DecideAsync(desk.Reviewer, claim, "PriceAbovePlan", "Secret decision note.", "15000.00"))
        {
            Assert.Equal(HttpStatusCode.NoContent, decided.StatusCode);
        }

        var admin = (await new World(factory).StaffAsync(desk.Insurer.Clinic, StaffRole.ProviderAdmin)).Client;
        using var added = await admin.PostAsync(OutsideDesk.Insurers, new { name = OutsideDesk.InsurerName });
        var insurer = (await admin.JsonAsync(OutsideDesk.Insurers))[0].GetProperty("id").GetGuid();
        var writer = await StaffAsync(factory, desk.Insurer.Clinic, ClinicDuties.All);
        using var outside = new OutsideDesk { Clinic = desk.Insurer.Clinic, Admin = admin, Clerk = writer, Colleague = writer };
        var (status, record, text) = await outside.TryRecordAsync(outside.Facts(("insurerId", insurer), ("answeredBy", "Secret agent")));
        Assert.True(status is HttpStatusCode.Created, text);
        return new Clinic(desk, visit, request, approved, claim, document, record, file);
    }

    private static async Task<SecureClient> StaffAsync(ApiFactory factory, Organization clinic, ClinicDuties duties, StaffRole role = StaffRole.ProviderClerk) =>
        (await new World(factory).StaffAsync(clinic, role, duties)).Client;

    [Fact]
    public async Task Every_page_is_tried_without_the_duty_and_no_reason_note_or_document_comes_out()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var clinic = await FullClinicAsync(factory);
        using var desk = clinic.Desk;
        var of = desk.Insurer.Clinic;
        using var front = await StaffAsync(factory, of, ClinicDuties.FrontDesk);
        using var billing = await StaffAsync(factory, of, ClinicDuties.Billing);
        using var onlyAdministrator = await StaffAsync(factory, of, ClinicDuties.None, StaffRole.ProviderAdmin);

        // The address list of the whole program, so a new page is tried without anybody remembering it.
        var paths = (await File.ReadAllLinesAsync(Path.Combine(Repository.Root, "backend/tests/ZubeClaim.Tests/Security/access-rules.txt"), Cancel))
            .Where(l => l.StartsWith("GET /api/", StringComparison.Ordinal)).Select(l => l.Split(' ')[1]).ToList();
        Assert.True(paths.Count > 40);
        foreach (var (who, name) in new[] { (front, "front desk"), (billing, "billing"), (onlyAdministrator, "administrator without duties") })
        {
            foreach (var path in paths)
            {
                foreach (var id in new[] { clinic.Visit, clinic.Request, clinic.Approved, clinic.Claim, clinic.Outside })
                {
                    var address = path.Replace("{documentId:guid}", clinic.Document.ToString(), StringComparison.Ordinal).Replace("{fileId:guid}", clinic.File.ToString(), StringComparison.Ordinal).Replace("{kind}", "Claim", StringComparison.Ordinal)
                        .Replace("{id:guid}", id.ToString(), StringComparison.Ordinal).Replace("{checkId:guid}", id.ToString(), StringComparison.Ordinal);
                    if (address.Contains('{', StringComparison.Ordinal))
                    {
                        continue;
                    }

                    using var response = await who.Http.GetAsync(new Uri(address, UriKind.Relative), Cancel);
                    var text = await response.Content.ReadAsStringAsync(Cancel);
                    foreach (var secret in Secrets)
                    {
                        Assert.False(text.Contains(secret, StringComparison.OrdinalIgnoreCase), $"{name} reads \"{secret}\" at {address}");
                    }

                    if (!path.Contains("{id", StringComparison.Ordinal))
                    {
                        break; // the same address for every ID
                    }
                }
            }
        }

        // The same words are there for the insurance desk, so the search above means something.
        var full = (await desk.Clerk.JsonAsync($"/api/v1/claims/{clinic.Claim}")).GetRawText() + (await desk.Clerk.JsonAsync($"/api/v1/authorizations/{clinic.Request}")).GetRawText()
            + (await desk.Clerk.JsonAsync($"{OutsideDesk.Records}/{clinic.Outside}")).GetRawText() + (await desk.Clerk.JsonAsync($"/api/v1/authorizations/{clinic.Approved}")).GetRawText();
        foreach (var secret in Secrets.Where(s => s is not "Secret answer"))
        {
            Assert.Contains(secret, full, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Each_duty_opens_its_own_pages_and_no_others()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var clinic = await FullClinicAsync(factory);
        using var desk = clinic.Desk;
        using var front = await StaffAsync(factory, desk.Insurer.Clinic, ClinicDuties.FrontDesk);
        using var billing = await StaffAsync(factory, desk.Insurer.Clinic, ClinicDuties.Billing);
        foreach (var (path, forFront, forBilling) in new[]
        {
            ("/api/v1/visits", true, false), ($"/api/v1/visits/{clinic.Visit}", true, false), ("/api/v1/eligibility/insurers", true, false), (Work, true, true), ("/api/v1/dashboard", true, true),
            ("/api/v1/claims", false, true), ($"/api/v1/claims/{clinic.Claim}/money", false, true), ($"/api/v1/claims/{clinic.Claim}", false, false), ("/api/v1/authorizations", false, false),
            ($"/api/v1/authorizations/{clinic.Request}", false, false), ($"/api/v1/claims/{clinic.Claim}/documents/{clinic.Document}/content", false, false), (OutsideDesk.Records, false, false), ("/api/v1/notices", false, true),
        })
        {
            Assert.Equal((path, forFront ? HttpStatusCode.OK : HttpStatusCode.Forbidden, forBilling ? HttpStatusCode.OK : HttpStatusCode.Forbidden), (path, await front.StatusAsync(path), await billing.StatusAsync(path)));
        }

        // Billing: numbers, and accepting one.
        var money = await billing.JsonAsync($"/api/v1/claims/{clinic.Claim}/money");
        var decision = Assert.Single(money.GetProperty("decisions").EnumerateArray());
        Assert.Equal(("20000.00", "15000.00", "13500.00"), (money.GetProperty("total").GetString(), decision.GetProperty("allowed").GetString(), decision.GetProperty("insurerPays").GetString()));
        Assert.Equal("20000.00", (await billing.JsonAsync("/api/v1/claims")).EnumerateArray().Single(c => c.GetProperty("id").GetGuid() == clinic.Claim).GetProperty("total").GetString());
        var version = money.GetProperty("version").GetInt32();
        foreach (var step in new[] { "appeal", "cancel", "submit", "content", "authorization" })
        {
            foreach (var who in new[] { front, billing })
            {
                await ClaimDesk.ExpectAsync(who, $"{clinic.Claim}/{step}", new { version, message = "Please look again.", revision = 1, lines = Array.Empty<object>(), authorizationId = clinic.Approved }, HttpStatusCode.Forbidden);
            }
        }

        await ClaimDesk.ExpectAsync(front, $"{clinic.Claim}/accept", new { version }, HttpStatusCode.Forbidden);
        await ClaimDesk.ExpectAsync(billing, $"{clinic.Claim}/accept", new { version });
        Assert.True((await billing.JsonAsync($"/api/v1/claims/{clinic.Claim}/money")).GetProperty("isAccepted").GetBoolean());
        foreach (var path in new[] { $"/api/v1/visits/{clinic.Visit}/authorizations", $"/api/v1/visits/{clinic.Visit}/claim", $"/api/v1/authorizations/{clinic.Request}/cancel", $"{OutsideDesk.Records}/{clinic.Outside}/check" })
        {
            using var response = await front.PostAsync(path, new { reason = "A reason for care.", lineIds = Array.Empty<Guid>(), version = 1, how = "LookedInPortal" });
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Fact]
    public async Task Front_desk_opens_a_visit_and_learns_only_where_the_request_stands()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await AuthorizationDesk.OpenAsync(factory);
        using var front = await StaffAsync(factory, desk.Insurer.Clinic, ClinicDuties.FrontDesk);
        using var asked = await desk.Insurer.AskAsync(front, service: "LENS");
        var check = JsonDocument.Parse(await asked.Content.ReadAsStringAsync(Cancel)).RootElement.GetProperty("checkId").GetGuid();
        using var opened = await front.PostAsync("/api/v1/visits", new { eligibilityCheckId = check });
        var visit = JsonDocument.Parse(await opened.Content.ReadAsStringAsync(Cancel)).RootElement.GetProperty("id").GetGuid();
        using (var saved = await front.PostAsync($"/api/v1/visits/{visit}/content", new { version = 1, lines = new[] { new { serviceCode = "LENS", quantity = 1, unitPrice = "20000.00" } } }))
        {
            Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        }

        await VisitDesk.ApprovedAsync(desk, visit, "20000.00", 0); // the insurance desk asked, and the insurer agreed
        var seen = await front.JsonAsync($"/api/v1/visits/{visit}");
        var request = Assert.Single(seen.GetProperty("requests").EnumerateArray());
        Assert.Equal(("Approved", null), (request.GetProperty("state").GetString(), request.GetProperty("code").GetString()));
        Assert.NotEqual(JsonValueKind.Null, (await desk.Clerk.JsonAsync($"/api/v1/visits/{visit}")).GetProperty("requests")[0].GetProperty("code").ValueKind);
        using var close = await front.PostAsync($"/api/v1/visits/{visit}/close", new { version = seen.GetProperty("version").GetInt32() });
        Assert.Equal(HttpStatusCode.Conflict, close.StatusCode); // the approval is unused, also if the front desk cannot see it
    }

    [Fact]
    public async Task Duties_are_given_by_the_administrator_and_take_effect_at_once()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        var clinic = await World.OrganizationAsync(OrganizationType.Provider);
        using var admin = (await world.StaffAsync(clinic, StaffRole.ProviderAdmin)).Client;
        var staff = $"/api/v1/organizations/{clinic.Id}/staff";
        async Task<JsonElement> JoinAsync(object invitation)
        {
            using (var invited = await admin.PostAsync($"/api/v1/organizations/{clinic.Id}/invitations", invitation))
            {
                Assert.Equal(HttpStatusCode.OK, invited.StatusCode);
            }

            var token = await world.LastInvitationTokenAsync();
            using var person = new SecureClient(factory);
            using var joined = await person.PostAsync("/api/v1/auth/accept-invitation", new { token, displayName = "Fictional Newcomer", password = "a long fictional phrase" });
            Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
            return await person.JsonAsync("/api/v1/me");
        }

        static string Duties(JsonElement e) => string.Join(',', e.GetProperty("duties").EnumerateArray().Select(d => d.GetString()));
        var plain = await JoinAsync(new { email = $"{Guid.NewGuid():N}@people.example", role = "ProviderClerk" });
        Assert.Equal(("FrontDesk", false), (Duties(plain.GetProperty("organization")), plain.GetProperty("mustSetUpTwoSteps").GetBoolean()));
        var desk = await JoinAsync(new { email = $"{Guid.NewGuid():N}@people.example", role = "ProviderClerk", duties = DeskAndBilling });
        Assert.Equal(("InsuranceDesk,Billing", true), (Duties(desk.GetProperty("organization")), desk.GetProperty("mustSetUpTwoSteps").GetBoolean()));

        // A person at the front desk gets the insurance desk: two-step sign-in is needed at once, on the very next request.
        var (clerk, person, membership) = await world.StaffAsync(clinic, StaffRole.ProviderClerk, ClinicDuties.FrontDesk);
        using var _ = clerk;
        Assert.Equal(HttpStatusCode.OK, await clerk.StatusAsync("/api/v1/visits"));
        async Task<HttpStatusCode> ChangeAsync(SecureClient by, Guid id, string[] duties, string status = "Active", string role = "ProviderClerk")
        {
            using var response = await by.SendAsync(HttpMethod.Patch, $"{staff}/{id}", new { role, status, duties });
            return response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.Forbidden, await ChangeAsync(clerk, membership.Id, ["InsuranceDesk"]));
        Assert.Equal(HttpStatusCode.NoContent, await ChangeAsync(admin, membership.Id, ["FrontDesk", "InsuranceDesk"]));
        Assert.Equal(HttpStatusCode.Forbidden, await clerk.StatusAsync("/api/v1/authorizations"));
        Assert.True((await clerk.JsonAsync("/api/v1/me")).GetProperty("mustSetUpTwoSteps").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, await ChangeAsync(admin, membership.Id, ["FrontDesk"]));
        Assert.Equal(HttpStatusCode.OK, await clerk.StatusAsync("/api/v1/visits"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await ChangeAsync(admin, membership.Id, []));
        Assert.Equal(HttpStatusCode.BadRequest, await ChangeAsync(admin, membership.Id, ["Everything"]));

        // The administrator's own duties, but never a clerk's own. Somebody stays at the insurance desk.
        using (var own = await admin.PostAsync("/api/v1/me/duties", new { duties = FrontOnly }))
        {
            Assert.Equal(HttpStatusCode.NoContent, own.StatusCode); // the newcomer above has the insurance desk
        }

        Assert.Equal(HttpStatusCode.Forbidden, await admin.StatusAsync("/api/v1/claims"));
        using (var own = await clerk.PostAsync("/api/v1/me/duties", new { duties = DeskOnly }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, own.StatusCode);
        }

        var last = (await admin.JsonAsync(staff)).EnumerateArray().Single(s => Duties(s).Contains("InsuranceDesk", StringComparison.Ordinal)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await ChangeAsync(admin, last, ["Billing"]));
        Assert.Equal(HttpStatusCode.NoContent, await ChangeAsync(admin, last, ["InsuranceDesk"], "Suspended")); // stopping somebody always works
        var actions = (await admin.JsonAsync("/api/v1/audit?area=staff")).EnumerateArray().Select(a => a.GetProperty("action").GetString()).ToList();
        Assert.Contains("staff.duties_changed", actions);
        Assert.Contains("staff.own_duties_changed", actions);
        Assert.NotNull(person);
    }

    [Fact]
    public async Task Work_is_taken_once_passed_only_to_the_right_duty_and_free_again_when_somebody_leaves()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var world = new World(factory);
        using var desk = await AuthorizationDesk.OpenAsync(factory);
        var of = desk.Insurer.Clinic;
        using var admin = (await world.StaffAsync(of, StaffRole.ProviderAdmin)).Client;
        using var front = await StaffAsync(factory, of, ClinicDuties.FrontDesk);
        var (second, secondPerson, membership) = await world.StaffAsync(of, StaffRole.ProviderClerk, ClinicDuties.InsuranceDesk);
        using var _ = second;
        var frontId = await MemberPortalTests.UserIdAsync(front);
        var request = await AuthorizationDesk.RequestedAsync(desk);
        static async Task<HttpStatusCode> Do(SecureClient who, Guid id, string step, Guid? colleague = null, string kind = "Authorization")
        {
            using var response = await who.PostAsync($"{Work}/{kind}/{id}/{step}", new { colleagueId = colleague ?? Guid.Empty });
            return response.StatusCode;
        }

        static async Task<JsonElement> Item(SecureClient who, Guid id) => (await who.JsonAsync(Work)).EnumerateArray().Single(w => w.GetProperty("id").GetGuid() == id);
        Assert.Equal(HttpStatusCode.NotFound, await Do(front, request, "take")); // not the front desk's work, but it sees where it stands
        var seen = await Item(front, request);
        Assert.Equal(("Requested", "WaitForInsurer", false, false), (seen.GetProperty("state").GetString(), seen.GetProperty("next").GetString(), seen.GetProperty("canOpen").GetBoolean(), seen.GetProperty("canTake").GetBoolean()));

        var people = new[] { desk.Clerk, second, admin, desk.Clerk, second };
        var together = await Task.WhenAll(people.Select(p => Do(p, request, "take")));
        Assert.Equal(1L, await AuthorizationDesk.OwnerAsync($"SELECT count(*) FROM app.work_tasks WHERE subject_id = '{request}'"));
        Assert.All(together, s => Assert.True(s is HttpStatusCode.NoContent or HttpStatusCode.Conflict));
        await AuthorizationDesk.OwnerAsync($"SELECT set_config('app.user_id', '{Guid.Empty}', false)");
        Assert.Equal(HttpStatusCode.NoContent, await Do(admin, request, "give-back")); // the administrator can always free it

        Assert.Equal(HttpStatusCode.NoContent, await Do(desk.Clerk, request, "take"));
        Assert.Equal(HttpStatusCode.Conflict, await Do(second, request, "take"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await Do(second, request, "give-back"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await Do(desk.Clerk, request, "pass", frontId)); // no duty for it
        Assert.DoesNotContain((await desk.Clerk.JsonAsync($"{Work}/colleagues/Authorization")).EnumerateArray(), c => c.GetProperty("id").GetGuid() == frontId);
        Assert.Equal(HttpStatusCode.NoContent, await Do(desk.Clerk, request, "pass", secondPerson.UserId));
        Assert.True((await Item(second, request)).GetProperty("isMine").GetBoolean());

        // Having a task shows who is on it. It never stops a colleague from helping.
        await AuthorizationDesk.StepAsync(desk.Clerk, request, "cancel");

        var other = await AuthorizationDesk.RequestedAsync(desk);
        Assert.Equal(HttpStatusCode.NoContent, await Do(second, other, "take"));
        using (var suspended = await admin.SendAsync(HttpMethod.Patch, $"/api/v1/organizations/{of.Id}/staff/{membership.Id}", new { role = "ProviderClerk", status = "Suspended" }))
        {
            Assert.Equal(HttpStatusCode.NoContent, suspended.StatusCode);
        }

        Assert.Equal(JsonValueKind.Null, (await Item(desk.Clerk, other)).GetProperty("takenBy").ValueKind);
        using var elsewhere = await StaffAsync(factory, await World.OrganizationAsync(OrganizationType.Provider), ClinicDuties.All);
        Assert.Equal(0, (await elsewhere.JsonAsync(Work)).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, await Do(elsewhere, other, "take"));
    }

    [Fact]
    public async Task List_of_work_says_what_is_next_and_never_gives_a_second_reviewer_away()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        using var billing = await StaffAsync(factory, desk.Insurer.Clinic, ClinicDuties.Billing);
        using var front = await StaffAsync(factory, desk.Insurer.Clinic, ClinicDuties.FrontDesk);
        async Task<string> Raw(SecureClient who) => (await who.JsonAsync(Work)).GetRawText();
        async Task<(string? Next, bool ForMe)> Next(SecureClient who, Guid id)
        {
            var item = (await who.JsonAsync(Work)).EnumerateArray().Single(w => w.GetProperty("id").GetGuid() == id);
            return (item.GetProperty("next").GetString(), item.GetProperty("forMe").GetBoolean());
        }

        var draft = await desk.DraftAsync();
        Assert.Equal(("SendClaim", true), await Next(desk.Clerk, draft));
        Assert.Equal(("SendClaim", false), await Next(front, draft));
        var large = await desk.UnderReviewAsync(ClaimDesk.Line(quantity: 20));
        var before = (await Raw(desk.Clerk), await Raw(front), await Raw(billing));
        using (await ClaimDesk.DecideAsync(desk.Reviewer, large, "MeetsPlan", null, "300000.00"))
        {
        }

        Assert.Equal("AwaitingSecondApproval", await ClaimDesk.StateAsync(desk.Reviewer, large));
        Assert.Equal(before, (await Raw(desk.Clerk), await Raw(front), await Raw(billing)));
        Assert.Equal(0, (await billing.JsonAsync($"/api/v1/claims/{large}/money")).GetProperty("decisions").GetArrayLength());
        Assert.Equal("UnderReview", (await billing.JsonAsync($"/api/v1/claims/{large}/money")).GetProperty("state").GetString());

        var partly = await desk.UnderReviewAsync(ClaimDesk.Line(price: "20000.00"));
        using (await ClaimDesk.DecideAsync(desk.Reviewer, partly, "PriceAbovePlan", "Above the price.", "15000.00"))
        {
        }

        Assert.Equal((("AcceptOrAppeal", true), ("AcceptOrAppeal", false)), (await Next(billing, partly), await Next(front, partly)));
        Assert.Equal(partly, (await desk.Clerk.JsonAsync(Work))[0].GetProperty("id").GetGuid()); // the most urgent is first
    }

    [Fact]
    public async Task Database_keeps_the_duties_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        var clinic = await FullClinicAsync(factory);
        using var desk = clinic.Desk;
        var of = desk.Insurer.Clinic;
        using var front = await StaffAsync(factory, of, ClinicDuties.FrontDesk);
        using var billing = await StaffAsync(factory, of, ClinicDuties.Billing);
        using var adminClient = await StaffAsync(factory, of, ClinicDuties.None, StaffRole.ProviderAdmin);
        var (frontId, billingId, admin, clerk) = (await MemberPortalTests.UserIdAsync(front), await MemberPortalTests.UserIdAsync(billing), await MemberPortalTests.UserIdAsync(adminClient), await MemberPortalTests.UserIdAsync(desk.Clerk));
        string[] onlyDesk = ["claim_revisions", "claim_lines", "claim_events", "claim_documents", "claim_decisions", "claim_decision_lines", "authorizations", "authorization_lines", "authorization_decisions",
            "authorization_decision_lines", "authorization_events", "authorization_files", "outside_insurers", "outside_records", "outside_services", "outside_events", "authorization_labels()", $"claim_authorized('{clinic.Claim}')", $"outside_people('{clinic.Outside}')"];
        foreach (var from in onlyDesk)
        {
            foreach (var who in new[] { frontId, billingId, admin })
            {
                Assert.Equal((from, 0L), (from, await MemberPortalTests.AskAsync(who, of.Id, $"SELECT count(*) FROM app.{from}")));
            }
        }

        foreach (var from in onlyDesk.Where(f => !f.StartsWith("claim_authorized", StringComparison.Ordinal)))
        {
            Assert.NotEqual((from, 0L), (from, await MemberPortalTests.AskAsync(clerk, of.Id, $"SELECT count(*) FROM app.{from}"))); // so the zeros above mean something
        }

        foreach (var (from, forFront, forBilling) in new[] { ("visits", true, false), ("visit_lines", true, false), ("eligibility_checks", true, false), ("visit_labels()", true, false), ($"visit_requests('{clinic.Visit}')", true, false),
            ("claims", true, true), ("claim_labels()", true, true), ("work_list()", true, true), ("claim_totals()", false, true), ($"claim_money('{clinic.Claim}')", false, true) })
        {
            Assert.Equal((from, forFront, forBilling, false), (from, (long)(await MemberPortalTests.AskAsync(frontId, of.Id, $"SELECT count(*) FROM app.{from}"))! > 0,
                (long)(await MemberPortalTests.AskAsync(billingId, of.Id, $"SELECT count(*) FROM app.{from}"))! > 0, (long)(await MemberPortalTests.AskAsync(admin, of.Id, $"SELECT count(*) FROM app.{from}"))! > 0));
        }

        // The clerk is on both. Our program would refuse the rest earlier, so the database is asked directly.
        foreach (var path in new[] { $"{Work}/Claim/{clinic.Claim}/take", $"{Work}/Authorization/{clinic.Request}/take" })
        {
            using var taken = await desk.Clerk.PostAsync(path);
            Assert.Equal(HttpStatusCode.NoContent, taken.StatusCode);
        }

        const string next = "version = version + 1";
        string Give(Guid who, int duties) => $"UPDATE app.staff_memberships SET duties = {duties} WHERE user_id = '{who}' RETURNING 1";
        foreach (var (who, state, sql) in new[]
        {
            (billingId, "ZC003", $"UPDATE app.claims SET state = 'AppealPending', {next} WHERE id = '{clinic.Claim}'"), (billingId, "ZC003", $"UPDATE app.claims SET {next} WHERE id = '{clinic.Claim}'"),
            (admin, "ZC003", $"UPDATE app.staff_memberships SET duties = 1 WHERE organization_id = '{of.Id}' AND user_id <> '{admin}'"), // at least one stays at the insurance desk
            (admin, "23514", $"UPDATE app.staff_memberships SET duties = 8 WHERE user_id = '{frontId}'"), (admin, "23514", $"UPDATE app.staff_memberships SET duties = 0 WHERE user_id = '{frontId}'"),
            (frontId, "ZC003", "SELECT app.set_my_duties(7)"), (frontId, "ZC003", $"INSERT INTO app.work_tasks (id, provider_id, kind, subject_id, taken_by, taken_at) VALUES (gen_random_uuid(), '{of.Id}', 'Claim', '{clinic.Claim}', '{frontId}', now())"),
            (clerk, "ZC003", $"INSERT INTO app.work_tasks (id, provider_id, kind, subject_id, taken_by, taken_at) VALUES (gen_random_uuid(), '{of.Id}', 'Claim', '{clinic.Claim}', '{billingId}', now())"),
            (clerk, "ZC003", $"INSERT INTO app.work_tasks (id, provider_id, kind, subject_id, taken_by, taken_at) VALUES (gen_random_uuid(), '{of.Id}', 'Claim', gen_random_uuid(), '{clerk}', now())"),
            (billingId, "ZC003", $"UPDATE app.work_tasks SET taken_by = '{billingId}' WHERE subject_id = '{clinic.Claim}'"), (billingId, "ZC003", $"DELETE FROM app.work_tasks WHERE subject_id = '{clinic.Claim}'"),
            (clerk, "ZC003", $"UPDATE app.work_tasks SET taken_by = '{frontId}' WHERE subject_id = '{clinic.Request}'"), (clerk, "ZC003", $"UPDATE app.work_tasks SET taken_by = '{billingId}' WHERE subject_id = '{clinic.Request}'"),
            (clerk, "42501", $"UPDATE app.work_tasks SET subject_id = gen_random_uuid() WHERE subject_id = '{clinic.Claim}'"),
        })
        {
            try
            {
                await MemberPortalTests.RefusedAsync(who, of.Id, state, sql);
            }
            catch (Exception problem) when (problem is Xunit.Sdk.XunitException)
            {
                Assert.Fail($"{sql}: {problem.Message}");
            }
        }

        // Changing oneself, or without being an administrator, changes nothing at all.
        foreach (var (who, sql) in new[] { (frontId, Give(frontId, 7)), (billingId, Give(frontId, 7)), (clerk, Give(clerk, 5)), (admin, Give(admin, 7)), (frontId, $"UPDATE app.claims SET accepted_at = now(), {next} WHERE id = '{clinic.Claim}' RETURNING 1") })
        {
            Assert.Null(await MemberPortalTests.AskAsync(who, of.Id, sql));
        }

        Assert.Equal(1, await MemberPortalTests.AskAsync(admin, of.Id, Give(frontId, 3)));
    }
}
