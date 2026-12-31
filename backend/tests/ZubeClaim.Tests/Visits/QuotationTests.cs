using System.Net;
using System.Text.Json;
using ZubeClaim.Application.Claims;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;
using static ZubeClaim.Tests.Support.QuotationDesk;
using A = ZubeClaim.Tests.Support.AuthorizationDesk;
using L = ZubeClaim.Tests.Support.VisitDesk.Line;

namespace ZubeClaim.Tests.Visits;

/// <summary>Estimates for the patient and "Is this claim complete?" (ADR-041, TR-95, TR-96 and TR-112 to TR-115).</summary>
public sealed class QuotationTests
{
    private static DateOnly Today => Insurer.Today;

    [Fact]
    public async Task Quotation_and_later_decision_give_the_same_amounts_until_nothing_is_left()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await A.OpenAsync(factory);
        var random = new Random(5);
        // One patient, several visits: each uses up a part of the lenses (two in 24 months) and of the year.
        for (var round = 0; round < 6; round++)
        {
            string Price(int from, int to) => $"{random.Next(from, to)}.{random.Next(0, 100):00}";
            L[] lines = [new("CONSULT", random.Next(1, 3), Price(9_000, 19_000)), new("BASIC", 1, Price(3_000, 7_000))];
            if (round is 0 or 3)
            {
                lines = [.. lines, new("LASER", 1, "120000.00")];
            }

            var visit = await VisitDesk.OpenedAsync(desk, null, lines);
            if (lines.Length == 3)
            {
                await VisitDesk.ApprovedAsync(desk, visit, "110000.00", 2); // 99,000 for the insurer, below the second approval
            }

            var quoted = await MadeAsync(desk.Clerk, visit);
            var claim = await VisitDesk.ClaimAsync(desk.Clerk, visit);
            await A.SendAsync(desk, claim);
            var seen = (await desk.Reviewer.JsonAsync($"/api/v1/claims/{claim}")).GetProperty("revisions")[0].GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("suggested").GetString()!).ToArray();
            Assert.Equal(seen, Option(quoted, 1).GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("allowed").GetString()!));
            var isFull = Option(quoted, 1).GetProperty("lines").EnumerateArray().All(l => l.GetProperty("allowed").GetString() == l.GetProperty("amount").GetString());
            using (var decided = await ClaimDesk.DecideAsync(desk.Reviewer, claim, isFull ? "MeetsPlan" : "PriceAbovePlan", "A fictional note.", seen))
            {
                Assert.True(decided.IsSuccessStatusCode, await decided.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            }

            Assert.Equal(Money(quoted).Insurer, (await desk.Reviewer.JsonAsync($"/api/v1/claims/{claim}")).GetProperty("decisions")[0].GetProperty("insurerPays").GetString());
            Assert.Null(Money(quoted).IfAgreed);
        }
    }

    [Fact]
    public async Task Without_the_insurers_yes_the_patient_pays_and_the_visits_own_approval_counts_once()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await A.OpenAsync(factory);
        var visit = await VisitDesk.OpenedAsync(desk, null, new L("LENS", 2, "20000.00"), new L("CONSULT", 1, "18000.00"));
        Assert.Equal(("44500.00", "13500.00", "8500.00"), Money(await MadeAsync(desk.Clerk, visit)));
        await VisitDesk.ApprovedAsync(desk, visit, "40000.00", 0);
        // The approval has set aside both lenses. They are this visit's own, so they are not missing here.
        Assert.Equal(("8500.00", "49500.00", null), Money(await MadeAsync(desk.Clerk, visit)));
        var claim = await VisitDesk.ClaimAsync(desk.Clerk, visit); // linked to a draft it stays the same
        Assert.Equal(("8500.00", "49500.00", null), Money(await MadeAsync(desk.Clerk, visit)));
        Assert.Equal([("PriceAbovePlan", false, "CONSULT")], await ReadinessAsync(desk.Clerk, claim));

        // For another visit of the same patient they are gone.
        var second = await VisitDesk.OpenedAsync(desk, Today.AddDays(-1), new L("BASIC", 1, "5000.00"));
        var line = Option(await MadeAsync(desk.Clerk, second), 1).GetProperty("lines")[0];
        Assert.Equal(("BenefitUsedUp", "5000.00"), (line.GetProperty("finding").GetString(), line.GetProperty("patientPays").GetString()));
    }

    [Fact]
    public async Task The_cheaper_choice_stands_first_and_the_chosen_one_becomes_the_visit()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await A.OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var visit = await VisitDesk.OpenedAsync(desk, null, new L("CONSULT", 1, "15000.00"), new L("BASIC", 1, "9000.00"));
        L cheaper = new("BASIC", 1, "4000.00");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await TryAsync(desk.Clerk, visit, null, new L("CONSULT", 1, "15000.00"), new L("BASIC", 1, "9000.00"))); // the same twice is no choice
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await TryAsync(desk.Clerk, visit, null, new L("UNKNOWN", 1, "1.00")));
        var made = await MadeAsync(desk.Clerk, visit, new L("CONSULT", 1, "15000.00"), cheaper);
        Assert.Equal([2, 1], made.GetProperty("options").EnumerateArray().Select(o => o.GetProperty("number").GetInt32()));
        Assert.Equal(("1900.00", "6000.00"), (Money(made, 2).Patient, Money(made).Patient));
        var mine = (await member.JsonAsync("/api/v1/my/quotations"))[0];
        Assert.Equal((true, made.GetProperty("options").GetRawText()), (mine.GetProperty("isCurrent").GetBoolean(), mine.GetProperty("options").GetRawText()));

        var together = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => ChooseAsync(desk.Clerk, visit, made, 2 - (i % 2))));
        Assert.Equal((1, 4), (together.Count(s => s is HttpStatusCode.NoContent), together.Count(s => s is HttpStatusCode.Conflict)));
        var after = (await ListAsync(desk.Clerk, visit))[0];
        var chosen = after.GetProperty("chosenOption").GetInt32();
        Assert.False(after.GetProperty("isOutdated").GetBoolean());
        Assert.Equal(chosen == 2 ? "19000.00" : "24000.00", (await VisitDesk.ReadAsync(desk.Clerk, visit)).GetProperty("total").GetString());
        Assert.Equal((chosen, false), ((await member.JsonAsync("/api/v1/my/quotations"))[0].GetProperty("chosenOption").GetInt32(), (await member.JsonAsync("/api/v1/my/quotations"))[0].GetProperty("isCurrent").GetBoolean()));

        // A change of the visit ends an estimate.
        var old = await MadeAsync(desk.Clerk, visit, new L("CONSULT", 1, "1.00"));
        await VisitDesk.FillAsync(desk.Clerk, visit, new L("CONSULT", 2, "15000.00"));
        Assert.False((await ListAsync(desk.Clerk, visit))[0].GetProperty("isCurrent").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, await ChooseAsync(desk.Clerk, visit, old, 2));
        Assert.Equal(HttpStatusCode.Conflict, await TryAsync(desk.Clerk, visit, 1)); // made from an old page
        var last = await MadeAsync(desk.Clerk, visit, new L("CONSULT", 1, "2.00"));
        Assert.Equal(HttpStatusCode.NoContent, await ChooseAsync(desk.Clerk, visit, last, 2));
        Assert.Equal("2.00", (await VisitDesk.ReadAsync(desk.Clerk, visit)).GetProperty("total").GetString());
    }

    [Fact]
    public async Task An_old_quotation_gives_no_money_and_a_waiting_second_reviewer_stays_secret()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await A.OpenAsync(factory);
        var visit = await VisitDesk.OpenedAsync(desk, null, new L("BASIC", 2, "5000.00"));
        var before = await MadeAsync(desk.Clerk, visit);
        Assert.Equal(("1000.00", "9000.00", null), Money(before));

        // A large decision waits for its second reviewer. The clinic must not notice, not even from what is left for the year.
        var year = await VisitDesk.OpenedAsync(desk, Today.AddDays(-2), new L("CONSULT", 40, "15000.00"));
        var full = Money(await MadeAsync(desk.Clerk, year));
        var large = await A.TakenAsync(desk, Today.AddDays(5), ("LASER", 1, "300000.00"));
        await A.DecideAsync(desk.Reviewer, large, HttpStatusCode.NoContent, "300000.00");
        Assert.Equal("AwaitingSecondApproval", await A.StateAsync(desk.Reviewer, large));
        Assert.Equal(full, Money(await MadeAsync(desk.Clerk, year)));
        await A.StepAsync(desk.SecondReviewer, large, "confirm");
        Assert.NotEqual(full, Money(await MadeAsync(desk.Clerk, year)));

        // Another approval takes both lenses. The old estimate changes nothing about that.
        await A.ApprovedAsync(desk, null, 2);
        var claim = await VisitDesk.ClaimAsync(desk.Clerk, visit);
        Assert.Contains(("MoreThanLeft", false, "BASIC"), await ReadinessAsync(desk.Clerk, claim));
        await A.SendAsync(desk, claim); // advice stops nobody
        using var decided = await ClaimDesk.DecideAsync(desk.Reviewer, claim, "MeetsPlan", null, "10000.00");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, decided.StatusCode);
    }

    [Fact]
    public async Task Only_the_clinics_two_desks_with_two_steps_and_the_patient_see_a_quotation()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await A.OpenAsync(factory, Family.ChildBorn);
        using var other = await A.OpenAsync(factory);
        var world = new World(factory);
        async Task<SecureClient> ClinicAsync(ClinicDuties duties, bool twoSteps)
        {
            var person = await world.PersonAsync(twoSteps);
            await World.JoinAsync(person, desk.Insurer.Clinic, StaffRole.ProviderClerk, duties);
            return await world.SignedInAsync(person);
        }

        using var plain = await ClinicAsync(ClinicDuties.FrontDesk, false);
        using var front = await ClinicAsync(ClinicDuties.FrontDesk, true);
        using var billing = await ClinicAsync(ClinicDuties.Billing, true);
        var (parent, link, _) = await Family.ParentAsync(factory, desk.Insurer);
        using var _1 = parent;
        using var stranger = await MemberDesk.JoinAsync(factory, other.Insurer);
        var visit = await VisitDesk.OpenedAsync(desk, null, new L("CONSULT", 1, "15000.00"));
        var made = await MadeAsync(front, visit); // the front desk makes them
        var path = $"{VisitDesk.Root}/{visit}/quotations";
        foreach (var (who, expected) in new[]
        {
            (desk.Clerk, HttpStatusCode.OK), (front, HttpStatusCode.OK), (plain, HttpStatusCode.Forbidden), (billing, HttpStatusCode.Forbidden), (desk.Reviewer, HttpStatusCode.Forbidden),
            (desk.Insurer.Admin, HttpStatusCode.Forbidden), (parent, HttpStatusCode.Forbidden), (other.Clerk, HttpStatusCode.NotFound),
        })
        {
            Assert.Equal(expected, await who.StatusAsync(path));
        }

        Assert.Equal(HttpStatusCode.Forbidden, await TryAsync(plain, visit, 1));
        Assert.Equal(HttpStatusCode.NotFound, await TryAsync(other.Clerk, visit, 1));
        Assert.Equal(HttpStatusCode.NotFound, await ChooseAsync(other.Clerk, visit, made, 1));
        Assert.Equal(1, (await parent.JsonAsync(Family.Of(desk.Insurer.MemberId, "quotations"))).GetArrayLength());
        Assert.Equal(0, (await parent.JsonAsync("/api/v1/my/quotations")).GetArrayLength()); // it is the child's, not the parent's own
        Assert.Equal(HttpStatusCode.NotFound, await stranger.StatusAsync(Family.Of(desk.Insurer.MemberId, "quotations")));
        Assert.Equal(0, (await stranger.JsonAsync("/api/v1/my/quotations")).GetArrayLength());
        Assert.True((await parent.JsonAsync(Family.Of(desk.Insurer.MemberId, "cover-checks"))).GetArrayLength() >= 2); // each estimate is a question about cover
        await desk.Insurer.ExpectAsync(HttpMethod.Post, $"{Family.Links}/{link}/end", new { }, HttpStatusCode.NoContent);
        Assert.Equal(HttpStatusCode.NotFound, await parent.StatusAsync(Family.Of(desk.Insurer.MemberId, "quotations")));
    }

    [Fact]
    public async Task The_eye_rule_of_an_approval_is_the_same_here_and_in_the_database()
    {
        var all = Enum.GetValues<EyeSide>();
        var here = string.Join(' ', from one in all from other in all where one.Fits(other) select $"{one}>{other}");
        var values = string.Join(", ", all.Select((e, i) => $"('{e}', {i})"));
        Assert.Equal(here, await A.OwnerAsync($"SELECT string_agg(a.e || '>' || b.e, ' ' ORDER BY a.i, b.i) FROM (VALUES {values}) a(e, i) CROSS JOIN (VALUES {values}) b(e, i) WHERE app.eye_fits(a.e, b.e)"));
        Assert.DoesNotContain("Right>Left", here, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Too_many_quotations_are_refused_like_too_many_questions()
    {
        await using var factory = new ApiFactory { RealDatabase = true, OverviewsPerHour = 2 };
        using var desk = await A.OpenAsync(factory);
        var visit = await VisitDesk.OpenedAsync(desk, null, new L("CONSULT", 1, "15000.00"));
        await MadeAsync(desk.Clerk, visit);
        await MadeAsync(desk.Clerk, visit);
        Assert.Equal(HttpStatusCode.TooManyRequests, await TryAsync(desk.Clerk, visit));
        Assert.Equal(2, (await ListAsync(desk.Clerk, visit)).GetArrayLength());
    }

    [Fact]
    public async Task The_check_of_a_claim_names_every_gap_and_stops_nothing_new()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await A.OpenAsync(factory);
        var visit = await VisitDesk.OpenedAsync(desk, null, new L("LENS", 1, "20000.00"), new L("CONSULT", 1, "18000.00"));
        var claim = await VisitDesk.ClaimAsync(desk.Clerk, visit);
        Assert.Equal([("ApprovalMissing", false, "LENS"), ("PriceAbovePlan", false, "CONSULT")], await ReadinessAsync(desk.Clerk, claim));
        factory.Scanner.Answer = ScanAnswer.Unavailable;
        await ClaimDesk.UploadedAsync(desk.Clerk, claim, name: "bill.pdf");
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{claim}/content", new { version = await ClaimDesk.VersionAsync(desk.Clerk, claim), note = "A fictional note.", lines = new[] { ClaimDesk.Line("BASIC", "5000.00", 3), ClaimDesk.Line("MAGIC", "10.00") } });
        Assert.Equal([("FileNotScanned", true, "bill.pdf"), ("NotPaid", false, "MAGIC"), ("MoreThanLeft", false, "BASIC"), ("DiffersFromVisit", false, "")], await ReadinessAsync(desk.Clerk, claim));

        // Nobody else, and nothing about cover once the check is old.
        Assert.Equal(HttpStatusCode.Forbidden, await desk.Reviewer.StatusAsync($"/api/v1/claims/{claim}/readiness"));
        await A.OwnerAsync($"UPDATE app.eligibility_checks SET expires_at = now() - interval '1 hour', checked_at = checked_at - interval '30 hours' WHERE provider_id = '{desk.Insurer.Clinic.Id}'");
        Assert.Equal(["FileNotScanned", "CheckTooOld", "DiffersFromVisit"], (await ReadinessAsync(desk.Clerk, claim)).Select(i => i.Kind));

        var empty = await desk.DraftAsync();
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{empty}/content", new { version = await ClaimDesk.VersionAsync(desk.Clerk, empty), note = (string?)null, lines = Array.Empty<object>() });
        Assert.Equal([("NoServices", true, "")], await ReadinessAsync(desk.Clerk, empty));
        var sent = await desk.SubmittedAsync();
        Assert.Equal(HttpStatusCode.NotFound, await desk.Clerk.StatusAsync($"/api/v1/claims/{sent}/readiness"));
    }

    [Fact]
    public async Task Database_keeps_quotations_unchanged_and_away_from_others_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await A.OpenAsync(factory);
        using var other = await A.OpenAsync(factory);
        var (clinic, insurer) = (desk.Insurer.Clinic.Id, desk.Insurer.Organization.Id);
        var (clerk, reviewer, stranger) = (await MemberPortalTests.UserIdAsync(desk.Clerk), await MemberPortalTests.UserIdAsync(desk.Reviewer), await MemberPortalTests.UserIdAsync(other.Clerk));
        var visit = await VisitDesk.OpenedAsync(desk, null, new L("CONSULT", 1, "15000.00"));
        var first = (await MadeAsync(desk.Clerk, visit)).GetProperty("id").GetGuid();
        var made = (await MadeAsync(desk.Clerk, visit)).GetProperty("id").GetGuid();
        var version = (await VisitDesk.ReadAsync(desk.Clerk, visit)).GetProperty("version").GetInt32();
        string Make(int of, string until, Guid by) => $"INSERT INTO app.quotations (id, visit_id, visit_version, services, other_services, created_by, created_at, valid_until) VALUES (gen_random_uuid(), '{visit}', {of}, 1, 0, '{by}', now(), now() + interval '{until}')";
        string Add(int option, int position) => $"""
            INSERT INTO app.quotation_lines (id, quotation_id, option, position, service_code, description, quantity, unit_price, amount, eye, finding, allowed, insurer_pays, insurer_pays_if_agreed)
              SELECT gen_random_uuid(), quotation_id, {option}, {position}, service_code, description, quantity, unit_price, amount, eye, finding, allowed, insurer_pays, insurer_pays_if_agreed FROM app.quotation_lines WHERE quotation_id = '{made}'
            """;
        string Choose(Guid what, int option, Guid by) => $"UPDATE app.quotations SET chosen_option = {option}, chosen_by = '{by}', chosen_at = now() WHERE id = '{what}'";
        foreach (var (who, where, state, sql) in new[]
        {
            (clerk, clinic, "ZC003", Make(version + 1, "24 hours", clerk)), (clerk, clinic, "ZC003", Make(version, "24 days", clerk)), (clerk, clinic, "ZC003", Make(version, "24 hours", reviewer)),
            (clerk, clinic, "ZC003", Add(1, 2)), (clerk, clinic, "ZC003", Add(2, 1)), (clerk, clinic, "23505", Add(1, 1)), // nothing is added later
            (clerk, clinic, "42501", $"UPDATE app.quotation_lines SET insurer_pays = 0 WHERE quotation_id = '{made}'"), (clerk, clinic, "42501", $"UPDATE app.quotations SET valid_until = now() + interval '9 days' WHERE id = '{made}'"),
            (clerk, clinic, "42501", "DELETE FROM app.quotations"), (clerk, clinic, "ZC003", Choose(first, 1, clerk)), (clerk, clinic, "ZC003", Choose(made, 1, reviewer)), (clerk, clinic, "23514", Choose(made, 2, clerk)),
            (clerk, clinic, "42501", $"SELECT * FROM app.care_facts('{desk.Insurer.EnrollmentId}', '{clinic}', app.today(), NULL)"),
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

        var claim = await VisitDesk.ClaimAsync(desk.Clerk, visit);
        Assert.Equal(1L, await MemberPortalTests.AskAsync(clerk, clinic, $"SELECT count(*) FROM app.quotation_facts('{visit}') WHERE code = 'CONSULT'"));
        foreach (var (who, where) in new[] { (reviewer, insurer), (stranger, other.Insurer.Clinic.Id) })
        {
            foreach (var from in new[] { "quotations", "quotation_lines", $"quotation_facts('{visit}')", $"visit_agreed('{visit}')", $"claim_facts('{claim}')", "my_quotations()" })
            {
                Assert.Equal(0L, await MemberPortalTests.AskAsync(who, where, $"SELECT count(*) FROM app.{from}"));
            }
        }

        // A colleague who has not asked about cover gets no amounts either.
        var (_, colleague, _) = await new World(factory).StaffAsync(desk.Insurer.Clinic, StaffRole.ProviderClerk);
        Assert.Equal(0L, await MemberPortalTests.AskAsync(colleague.UserId, clinic, $"SELECT count(*) FROM app.quotation_facts('{visit}')"));

        // Nothing that decides, holds or pays reads an estimate.
        Assert.Equal(0L, await A.OwnerAsync("""
            SELECT count(*) FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace WHERE n.nspname = 'app' AND p.prosrc ~ 'quotation'
              AND p.proname NOT IN ('guard_quotation', 'guard_quotation_line', 'my_quotations', 'my_quotation_lines')
            """));
    }
}
