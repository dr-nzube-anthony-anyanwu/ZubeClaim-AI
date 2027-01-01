using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;
using A = ZubeClaim.Tests.Support.AuthorizationDesk;
using M = ZubeClaim.Tests.Support.MoneyDesk;

namespace ZubeClaim.Tests.Receipts;

/// <summary>What a clinic is still owed, and what it noted as arrived (ADR-043, TR-97, TR-98 and TR-116 to TR-119).</summary>
public sealed class ClinicMoneyTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private static string Today => A.Day(Insurer.Today);

    [Fact]
    public async Task Unpaid_claims_by_age_add_up_to_the_kobo_and_each_stands_in_one_group()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var (claims, clerk) = (desk.Claims, desk.Claims.Clerk);
        var me = await MemberPortalTests.UserIdAsync(clerk);
        var random = new Random(6);
        var expected = new Dictionary<string, decimal> { ["UpTo30"] = 0, ["UpTo60"] = 0, ["UpTo90"] = 0, ["Over90"] = 0 };
        foreach (var (days, age) in new[] { (0, "UpTo30"), (30, "UpTo30"), (31, "UpTo60"), (45, "UpTo60"), (60, "UpTo60"), (61, "UpTo90"), (90, "UpTo90"), (91, "Over90"), (200, "Over90") })
        {
            var price = random.Next(100, 2_000_000) / 100m;
            expected[age] += price;
            await M.SentAsync(claims, me, days, price);
        }

        await claims.DraftAsync(); // not sent, so nobody owes anything
        var overview = await M.OverviewAsync(clerk);
        var waiting = overview.GetProperty("parts").EnumerateArray().Single(p => p.GetProperty("part").GetString() == "WithInsurer");
        Assert.Equal(expected.Select(e => (e.Key, e.Value.ToString("0.00", CultureInfo.InvariantCulture))),
            waiting.GetProperty("ages").EnumerateArray().Select(a => (a.GetProperty("age").GetString()!, a.GetProperty("amount").GetString()!)));
        Assert.Equal((9, expected.Values.Sum()), (waiting.GetProperty("claims").GetInt32(), decimal.Parse(waiting.GetProperty("amount").GetString()!, CultureInfo.InvariantCulture)));

        // Each step moves a claim to exactly one other group.
        var id = await claims.UnderReviewAsync(ClaimDesk.Line(price: "18000.00"));
        Assert.Equal(10, (await M.PartAsync(clerk, "WithInsurer")).Claims);
        await ClaimDesk.StepAsync(claims.Reviewer, id, "ask");
        Assert.Equal((9, (1, "18000.00")), ((await M.PartAsync(clerk, "WithInsurer")).Claims, await M.PartAsync(clerk, "YourTurn")));
        var partly = await claims.UnderReviewAsync(ClaimDesk.Line(price: "18000.00"));
        using (var decided = await ClaimDesk.DecideAsync(claims.Reviewer, partly, "PriceAbovePlan", "Fictional reason.", "15000.00"))
        {
            Assert.Equal(HttpStatusCode.NoContent, decided.StatusCode);
        }

        Assert.Equal((2, "31500.00"), await M.PartAsync(clerk, "YourTurn")); // the question, and the offer of 13,500
        Assert.Equal((0, "0.00"), await M.PartAsync(clerk, "Agreed"));
        await ClaimDesk.StepAsync(clerk, partly, "accept");
        Assert.Equal(((1, "18000.00"), (1, "13500.00")), (await M.PartAsync(clerk, "YourTurn"), await M.PartAsync(clerk, "Agreed")));
        var refused = await claims.UnderReviewAsync(ClaimDesk.Line(price: "1000.00"));
        using (var decided = await ClaimDesk.DecideAsync(claims.Reviewer, refused, "MissingEvidence", "Fictional reason.", "0.00"))
        {
            Assert.Equal(HttpStatusCode.NoContent, decided.StatusCode);
        }

        Assert.Null(await M.ClaimAsync(clerk, refused));
        // The list and the sums are the same claims.
        var list = (await clerk.JsonAsync($"{M.Root}/claims")).EnumerateArray().ToList();
        foreach (var part in new[] { "WithInsurer", "YourTurn", "Agreed" })
        {
            var mine = list.Where(c => c.GetProperty("part").GetString() == part).ToList();
            Assert.Equal(await M.PartAsync(clerk, part), (mine.Count, mine.Sum(c => decimal.Parse(c.GetProperty("open").GetString()!, CultureInfo.InvariantCulture)).ToString("0.00", CultureInfo.InvariantCulture)));
        }

        Assert.Equal(list.Count, list.Select(c => c.GetProperty("claimId").GetGuid()).Distinct().Count());
    }

    [Fact]
    public async Task Missing_money_is_shown_for_its_claim_and_a_note_changes_no_claim_decision_payment_or_ledger()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var (clerk, insurer) = (desk.Claims.Clerk, desk.Claims.Insurer.Organization.Id);
        var id = await desk.ApprovedAsync();
        Assert.Null(await M.DifferenceAsync(clerk, id)); // agreed, and the insurer has time to pay
        Assert.Equal("Paid", await FinanceDesk.StepAsync(desk.Second, await desk.PreparedAsync(id), "authorize"));
        Assert.Equal(("NothingArrived", "13500.00", Today), await M.DifferenceAsync(clerk, id));
        var before = await BooksAsync(insurer);

        var day = Insurer.Today.AddDays(-1);
        var note = await M.NotedAsync(clerk, insurer, "13000.00", "TRF 77", day, (id, "13000.00"));
        Assert.Equal(("TooLittle", "500.00", A.Day(day)), await M.DifferenceAsync(clerk, id));
        Assert.Equal((1, "500.00"), await M.PartAsync(clerk, "Agreed"));
        var rest = await M.NotedAsync(clerk, insurer, "800.00", "TRF 78", null, (id, "500.00"));
        Assert.Null(await M.ClaimAsync(clerk, id)); // everything arrived
        var shown = (await clerk.JsonAsync($"{M.Root}/received")).EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == rest);
        Assert.Equal(("300.00", 1, "Fictional Person"), (shown.GetProperty("notMatched").GetString(), shown.GetProperty("claims").GetArrayLength(), shown.GetProperty("notedBy").GetString()));
        await M.NotedAsync(clerk, insurer, "20.00", "TRF 79", null, (id, "20.00"));
        Assert.Equal(("TooMuch", "20.00", Today), await M.DifferenceAsync(clerk, id));

        // A mistake is taken back once, stays visible, and no longer counts.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await M.TakeBackAsync(clerk, note, "no"));
        Assert.Equal(HttpStatusCode.NoContent, await M.TakeBackAsync(clerk, note));
        Assert.Equal(HttpStatusCode.Conflict, await M.TakeBackAsync(clerk, note));
        Assert.Equal(("TooLittle", "12980.00", Today), await M.DifferenceAsync(clerk, id));
        var old = (await clerk.JsonAsync($"{M.Root}/received")).EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == note);
        Assert.Equal(("Typed by mistake.", "Fictional Person"), (old.GetProperty("takenBack").GetProperty("reason").GetString(), old.GetProperty("takenBack").GetProperty("by").GetString()));
        Assert.Equal(before, await BooksAsync(insurer));

        // The insurer takes its payment back: nothing is agreed any more, so what arrived is too much.
        var payment = (await desk.First.JsonAsync("/api/v1/settlements"))[0].GetProperty("id").GetGuid();
        using (var reversal = await desk.First.PostAsync($"/api/v1/settlements/{payment}/reverse", new { reason = "Paid by mistake." }))
        {
            Assert.Equal(HttpStatusCode.Created, reversal.StatusCode);
            var reversed = (await reversal.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
            Assert.Equal("Paid", await FinanceDesk.StepAsync(desk.Second, reversed, "authorize"));
        }

        Assert.Equal(("TooMuch", "520.00", Today), await M.DifferenceAsync(clerk, id));
    }

    [Fact]
    public async Task The_same_money_is_noted_once_also_by_five_people_at_the_same_moment()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var (clerk, insurer) = (desk.Claims.Clerk, desk.Claims.Insurer.Organization.Id);
        var id = await desk.ApprovedAsync();
        var key = Guid.NewGuid();
        using var first = await M.NoteAsync(clerk, insurer, "100.00", "TRF 1", key: key, claims: (id, "100.00"));
        using var again = await M.NoteAsync(clerk, insurer, "100.00", "TRF 1", key: key, claims: (id, "100.00"));
        Assert.Equal(await first.Content.ReadAsStringAsync(Cancel), await again.Content.ReadAsStringAsync(Cancel)); // a double click
        using var similar = await M.NoteAsync(clerk, insurer, "100.00", "trf 1", Insurer.Today.AddDays(-1), claims: (id, "100.00"));
        Assert.Equal(HttpStatusCode.Conflict, similar.StatusCode);
        Assert.Contains("already noted", await similar.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        using var another = await M.NoteAsync(clerk, insurer, "100.00", "TRF 1", isAnother: true, claims: (id, "100.00"));
        Assert.Equal(HttpStatusCode.Created, another.StatusCode);

        var together = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            using var response = await M.NoteAsync(clerk, insurer, "250.00", "TRF 2");
            return response.StatusCode;
        }));
        Assert.Equal((1, 4), (together.Count(s => s is HttpStatusCode.Created), together.Count(s => s is HttpStatusCode.Conflict)));
        Assert.Equal(3, (await clerk.JsonAsync($"{M.Root}/received")).GetArrayLength());

        // Impossible notes are refused, and nothing of them stays.
        var draft = await desk.Claims.DraftAsync();
        foreach (var (amount, reference, claim, part, status, reason) in new[]
        {
            ("10.00", "TRF 3", id, "10.01", HttpStatusCode.UnprocessableEntity, "add up to more"), ("10.00", "12345678901", id, "1.00", HttpStatusCode.UnprocessableEntity, "11 digits"),
            ("0.00", "TRF 3", id, "1.00", HttpStatusCode.UnprocessableEntity, "Enter how much"), ("10.00", "TRF 3", draft, "1.00", HttpStatusCode.Conflict, ""), ("10.00", "TRF 3", Guid.NewGuid(), "1.00", HttpStatusCode.Conflict, ""),
        })
        {
            using var refused = await M.NoteAsync(clerk, insurer, amount, reference, claims: (claim, part));
            Assert.Equal((reference, amount, part, status), (reference, amount, part, refused.StatusCode));
            Assert.Contains(reason, await refused.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        }

        Assert.Equal(3, (await clerk.JsonAsync($"{M.Root}/received")).GetArrayLength());
    }

    [Fact]
    public async Task Only_billing_opens_the_page_and_every_clinic_sees_its_own_money()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        using var other = await ClaimDesk.OpenAsync(factory);
        var insurer = desk.Claims.Insurer;
        var id = await desk.ApprovedAsync();
        var note = await M.NotedAsync(desk.Claims.Clerk, insurer.Organization.Id, "5.00", "TRF 5", null, (id, "5.00"));
        var world = new World(factory);
        using var billing = (await world.StaffAsync(insurer.Clinic, StaffRole.ProviderClerk, ClinicDuties.Billing)).Client;
        using var front = (await world.StaffAsync(insurer.Clinic, StaffRole.ProviderClerk, ClinicDuties.FrontDesk)).Client;
        using var insurance = (await world.StaffAsync(insurer.Clinic, StaffRole.ProviderClerk, ClinicDuties.InsuranceDesk)).Client;
        Assert.Equal((1, "13495.00"), await M.PartAsync(billing, "Agreed"));
        foreach (var client in new[] { front, insurance, insurer.Admin, desk.Claims.Reviewer, desk.First })
        {
            foreach (var path in new[] { "", "/claims", "/received" })
            {
                Assert.Equal(HttpStatusCode.Forbidden, await client.StatusAsync(M.Root + path));
            }

            Assert.Equal(HttpStatusCode.Forbidden, await M.TakeBackAsync(client, note));
            using var refused = await M.NoteAsync(client, insurer.Organization.Id, "1.00", null);
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        }

        // Another clinic: nothing to see, nothing to change, and no note about a claim or an insurer that is not its own.
        var stranger = other.Clerk;
        Assert.Equal((0, "0.00"), await M.PartAsync(stranger, "Agreed"));
        Assert.Equal(0, (await stranger.JsonAsync($"{M.Root}/claims")).GetArrayLength() + (await stranger.JsonAsync($"{M.Root}/received")).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, await M.TakeBackAsync(stranger, note));
        using var foreignClaim = await M.NoteAsync(stranger, other.Insurer.Organization.Id, "1.00", null, claims: (id, "1.00"));
        using var foreignInsurer = await M.NoteAsync(stranger, insurer.Organization.Id, "1.00", null);
        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.Conflict), (foreignClaim.StatusCode, foreignInsurer.StatusCode));

        // Sums first: the overview names no patient, neither by number nor by claim.
        var overview = (await M.OverviewAsync(billing)).GetRawText();
        Assert.DoesNotContain(insurer.MemberNumber, overview, StringComparison.Ordinal);
        Assert.DoesNotContain(id.ToString(), overview, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_waiting_second_reviewer_cannot_be_noticed_on_any_money_page()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var (claims, clerk) = (desk.Claims, desk.Claims.Clerk);
        var id = await claims.UnderReviewAsync(ClaimDesk.Line(quantity: 20));
        async Task<string> PagesAsync() => $"{(await M.OverviewAsync(clerk)).GetRawText()} {(await clerk.JsonAsync($"{M.Root}/claims")).GetRawText()}";
        var before = await PagesAsync();
        using (var decided = await ClaimDesk.DecideAsync(claims.Reviewer, id, "PriceAbovePlan", "Fictional reason.", "290000.00"))
        {
            Assert.Equal(HttpStatusCode.NoContent, decided.StatusCode);
        }

        Assert.Equal("AwaitingSecondApproval", await ClaimDesk.StateAsync(claims.Reviewer, id));
        Assert.Equal(before, await PagesAsync());
        using (var confirmed = await claims.SecondReviewer.PostAsync($"/api/v1/claims/{id}/confirm", new { version = await ClaimDesk.VersionAsync(claims.SecondReviewer, id), agreed = true, note = "A fictional note." }))
        {
            Assert.True(confirmed.IsSuccessStatusCode, $"{confirmed.StatusCode}");
        }

        Assert.Equal((1, "261000.00"), await M.PartAsync(clerk, "YourTurn"));
        Assert.NotEqual(before, await PagesAsync());
    }

    [Fact]
    public async Task Reasons_count_the_newest_decision_and_answer_times_leave_out_the_clinics_own_time()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var (claims, clerk) = (desk.Claims, desk.Claims.Clerk);
        var asked = await claims.UnderReviewAsync(ClaimDesk.Line(price: "18000.00"));
        await ClaimDesk.StepAsync(claims.Reviewer, asked, "ask");
        await ClaimDesk.ExpectAsync(clerk, $"{asked}/content", new { version = await ClaimDesk.VersionAsync(clerk, asked), note = "Here is the answer.", lines = new[] { ClaimDesk.Line(price: "18000.00") } });
        await ClaimDesk.ExpectAsync(clerk, $"{asked}/submit", new { revision = 2 });
        await ClaimDesk.StepAsync(claims.Reviewer, asked, "take");
        await DecideAsync(claims.Reviewer, asked, "PriceAbovePlan", "15000.00");
        var second = await claims.UnderReviewAsync(ClaimDesk.Line(price: "1000.00"));
        await DecideAsync(claims.Reviewer, second, "MissingEvidence", "0.00");
        await claims.SubmittedAsync(ClaimDesk.Line(price: "1.00")); // still waiting

        // Sent 10 hours ago, asked 7 hours ago, answered by the clinic 2 hours ago, decided 1 hour ago: 3 + 1 hours were the insurer's.
        await A.OwnerAsync($"""
            UPDATE app.claim_events e SET at = now() - make_interval(hours => h.ago) FROM (SELECT id, CASE "to" WHEN 'Draft' THEN 30 WHEN 'Submitted' THEN 10 WHEN 'NeedsInformation' THEN 7 WHEN 'Resubmitted' THEN 2
              WHEN 'PartiallyApproved' THEN 1 ELSE CASE WHEN claim_version < 6 THEN 8 ELSE 2 END END AS ago FROM app.claim_events WHERE claim_id = '{asked}') h WHERE h.id = e.id
            """);
        await A.OwnerAsync($"UPDATE app.claim_events SET at = now() - make_interval(hours => CASE \"to\" WHEN 'Denied' THEN 1 ELSE 13 END) WHERE claim_id = '{second}'");
        var overview = await M.OverviewAsync(clerk);
        var times = Assert.Single(overview.GetProperty("answerTimes").EnumerateArray());
        Assert.Equal((2, 1, 8.0, 12.0), (times.GetProperty("answers").GetInt32(), times.GetProperty("waiting").GetInt32(),
            Math.Round(times.GetProperty("medianHours").GetDouble(), 2), Math.Round(times.GetProperty("longestHours").GetDouble(), 2)));
        Assert.Equal([("PriceAbovePlan", 1, "3000.00"), ("MissingEvidence", 1, "1000.00")], Reasons(overview).OrderByDescending(r => r.Reason));

        // After an appeal the new decision counts, and the first answer stays the first answer.
        await ClaimDesk.StepAsync(clerk, second, "appeal");
        await ClaimDesk.StepAsync(claims.SecondReviewer, second, "take");
        await DecideAsync(claims.SecondReviewer, second, "MeetsPlan", "1000.00");
        overview = await M.OverviewAsync(clerk);
        Assert.Equal([("PriceAbovePlan", 1, "3000.00")], Reasons(overview));
        Assert.Equal((2, 12.0), (overview.GetProperty("answerTimes")[0].GetProperty("answers").GetInt32(), Math.Round(overview.GetProperty("answerTimes")[0].GetProperty("longestHours").GetDouble(), 2)));
    }

    [Fact]
    public async Task Database_keeps_the_notes_unchanged_and_away_from_others_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        using var other = await ClaimDesk.OpenAsync(factory);
        var i = desk.Claims.Insurer;
        var (clinic, insurer) = (i.Clinic.Id, i.Organization.Id);
        var id = await desk.ApprovedAsync();
        var second = await desk.ApprovedAsync("1000.00");
        var note = await M.NotedAsync(desk.Claims.Clerk, insurer, "100.00", "TRF 9", null, (id, "60.00"));
        var world = new World(factory);
        var (clerk, officer, stranger) = (await MemberPortalTests.UserIdAsync(desk.Claims.Clerk), await MemberPortalTests.UserIdAsync(desk.First), await MemberPortalTests.UserIdAsync(other.Clerk));
        var (_, front, _) = await world.StaffAsync(i.Clinic, StaffRole.ProviderClerk, ClinicDuties.FrontDesk);
        var (_, desk2, _) = await world.StaffAsync(i.Clinic, StaffRole.ProviderClerk, ClinicDuties.InsuranceDesk);
        var (_, colleague, _) = await world.StaffAsync(i.Clinic, StaffRole.ProviderClerk, ClinicDuties.Billing);
        string Note(Guid of, Guid from, Guid by, string day = "app.today()", string amount = "1") =>
            $"INSERT INTO app.received_payments (id, provider_id, insurer_id, creation_key, amount, arrived_on, way, claims, noted_by, noted_at) VALUES (gen_random_uuid(), '{of}', '{from}', gen_random_uuid(), {amount}, {day}, 'Cheque', 1, '{by}', now())";
        string Part(Guid claim) => $"INSERT INTO app.received_parts (id, payment_id, claim_id, amount) VALUES (gen_random_uuid(), '{note}', '{claim}', 1)";
        string Back(Guid by, string more = "") => $"UPDATE app.received_payments SET taken_back_by = '{by}', taken_back_at = now(), taken_back_reason = 'Fictional reason'{more} WHERE id = '{note}'";
        foreach (var (who, where, state, sql) in new[]
        {
            (clerk, clinic, "ZC003", Note(clinic, insurer, officer)), (clerk, clinic, "ZC003", Note(clinic, insurer, clerk, "app.today() + 1")), (clerk, clinic, "ZC003", Note(clinic, other.Insurer.Organization.Id, clerk)),
            (clerk, clinic, "23514", Note(clinic, insurer, clerk, amount: "0")), (clerk, clinic, "ZC003", Part(second)), // nothing is added later
            (clerk, clinic, "42501", $"UPDATE app.received_payments SET amount = 1 WHERE id = '{note}'"), (clerk, clinic, "42501", "DELETE FROM app.received_payments"), (clerk, clinic, "42501", "DELETE FROM app.received_parts"),
            (clerk, clinic, "42501", $"UPDATE app.received_parts SET amount = 1 WHERE payment_id = '{note}'"), (clerk, clinic, "ZC003", Back(officer)), (clerk, clinic, "42501", Back(clerk, ", amount = 1")),
            (front.UserId, clinic, "42501", Note(clinic, insurer, front.UserId)), (desk2.UserId, clinic, "42501", Note(clinic, insurer, desk2.UserId)), (officer, insurer, "ZC003", Note(clinic, insurer, officer)),
            (stranger, other.Insurer.Clinic.Id, "ZC003", Part(id)),
        })
        {
            try
            {
                await MemberPortalTests.RefusedAsync(who, where, state, sql);
            }
            catch (Exception problem) when (problem is Xunit.Sdk.XunitException)
            {
                Assert.Fail($"{sql}: {problem.Message}");
            }
        }

        // The sum is also checked by the database: one naira can be for one naira of claims, and for nothing more.
        string Both(string part) => $"""
            WITH n AS (SELECT gen_random_uuid() AS id) SELECT set_config('test.note', n.id::text, true) FROM n;
            INSERT INTO app.received_payments (id, provider_id, insurer_id, creation_key, amount, arrived_on, way, claims, noted_by, noted_at)
              VALUES (current_setting('test.note')::uuid, '{clinic}', '{insurer}', gen_random_uuid(), 1, app.today(), 'Cheque', 1, '{clerk}', now());
            INSERT INTO app.received_parts (id, payment_id, claim_id, amount) VALUES (gen_random_uuid(), current_setting('test.note')::uuid, '{id}', {part})
            """;
        await MemberPortalTests.AskAsync(clerk, clinic, Both("1")); // possible, and rolled back at once
        await MemberPortalTests.RefusedAsync(clerk, clinic, "ZC003", Both("1.01"));

        foreach (var (who, where, sees) in new[] { (colleague.UserId, clinic, true), (front.UserId, clinic, false), (desk2.UserId, clinic, false), (officer, insurer, false), (stranger, other.Insurer.Clinic.Id, false) })
        {
            foreach (var from in new[] { "received_payments", "received_parts", "clinic_money()", "received_notes(10)" })
            {
                Assert.Equal((from, sees), (from, (long)(await MemberPortalTests.AskAsync(who, where, $"SELECT count(*) FROM app.{from}"))! > 0));
            }

            Assert.Equal(0L, await MemberPortalTests.AskAsync(who, where, $"WITH x AS ({Back(who)} RETURNING 1) SELECT count(*) FROM x WHERE {(sees ? "false" : "true")}"));
        }

        // Nothing that decides or pays reads a note, and no payment or decision points at one.
        Assert.Equal(0L, await A.OwnerAsync("""
            SELECT count(*) FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace WHERE n.nspname = 'app' AND p.prosrc ~ 'received_'
              AND p.proname NOT IN ('guard_received_payment', 'guard_received_part', 'clinic_money', 'received_notes')
            """));
        Assert.Equal(0L, await A.OwnerAsync("SELECT count(*) FROM pg_proc WHERE prosrc ~ '(clinic_money|received_notes|refusal_reasons|insurer_answer_times)\\('"));
        Assert.Equal(1L, await A.OwnerAsync("""
            SELECT count(*) FROM pg_constraint c WHERE c.contype = 'f' AND c.confrelid IN ('app.received_payments'::regclass, 'app.received_parts'::regclass)
            """));
    }

    private static async Task DecideAsync(SecureClient reviewer, Guid claim, string reason, string allowed)
    {
        using var decided = await ClaimDesk.DecideAsync(reviewer, claim, reason, "Fictional reason.", allowed);
        Assert.True(decided.IsSuccessStatusCode, await decided.Content.ReadAsStringAsync(Cancel));
    }

    private static IEnumerable<(string Reason, int Claims, string NotPaid)> Reasons(JsonElement overview) =>
        overview.GetProperty("refusals").EnumerateArray().Select(r => (r.GetProperty("reason").GetString()!, r.GetProperty("claims").GetInt32(), r.GetProperty("notPaid").GetString()!));

    /// <summary>A fingerprint of everything that belongs to the insurer's side.</summary>
    private static async Task<string> BooksAsync(Guid insurer) => (string)(await A.OwnerAsync($"""
        SELECT md5(concat((SELECT string_agg(c::text, '|' ORDER BY c.id) FROM app.claims c WHERE c.insurer_id = '{insurer}'),
          (SELECT string_agg(e::text, '|' ORDER BY e.id) FROM app.claim_events e JOIN app.claims c ON c.id = e.claim_id WHERE c.insurer_id = '{insurer}'),
          (SELECT string_agg(d::text, '|' ORDER BY d.id) FROM app.claim_decisions d JOIN app.claims c ON c.id = d.claim_id WHERE c.insurer_id = '{insurer}'),
          (SELECT string_agg(s::text, '|' ORDER BY s.id) FROM app.settlements s WHERE s.insurer_id = '{insurer}'), (SELECT string_agg(l::text, '|' ORDER BY l.id) FROM app.ledger_entries l WHERE l.insurer_id = '{insurer}')))
        """))!;
}
