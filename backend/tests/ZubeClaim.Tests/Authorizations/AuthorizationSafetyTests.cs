using System.Net;
using System.Text.Json;
using Npgsql;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;
using static ZubeClaim.Tests.Support.AuthorizationDesk;

namespace ZubeClaim.Tests.Authorizations;

/// <summary>Races, secrets, roles and direct database access around authorizations (ADR-035).</summary>
public sealed class AuthorizationSafetyTests
{
    private const HttpStatusCode Ok = HttpStatusCode.NoContent;
    private const HttpStatusCode Conflict = HttpStatusCode.Conflict;
    private const HttpStatusCode Rule = HttpStatusCode.UnprocessableEntity;
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private static readonly DateOnly Today = Insurer.Today;

    [Fact]
    public async Task People_acting_together_cannot_take_the_same_benefit_or_authorization_twice()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        var requests = new List<Guid>();
        for (var i = 0; i < 6; i++)
        {
            requests.Add(await TakenAsync(desk, Today.AddDays(i)));
        }

        var basic = await ClaimAsync(desk, Today, ("BASIC", 1, "5000.00"));
        await SendAsync(desk, basic);
        var approvals = Task.WhenAll(requests.Select(r => TryDecideAsync(desk.Reviewer, r, "20000.00")));
        using var payment = await ClaimDesk.DecideAsync(desk.Reviewer, basic, "MeetsPlan", null, "5000.00"); // a claim for the same benefit in the same moment
        var results = (await approvals).Append(payment.StatusCode).ToList();
        Assert.Equal((2, 5), (results.Count(r => r is Ok), results.Count(r => r is Rule)));
        var (holds, uses, left, _) = await CountedAsync(desk);
        Assert.Equal((2, 0), (holds + uses, left));

        using var next = await OpenAsync(factory);
        var id = await ApprovedAsync(next);
        var claims = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            claims.Add(await ClaimAsync(next, Today, ("LENS", 1, "20000.00")));
        }

        var version = await VersionAsync(next.Clerk, id);
        var links = Task.WhenAll(claims.Select(c => UseAsync(next.Clerk, c, id)));
        using var cancel = await next.Clerk.PostAsync($"{Root}/{id}/cancel", new { version });
        var linked = (await links).Count(r => r is Ok);
        Assert.Equal(1, linked + (cancel.StatusCode is Ok ? 1 : 0)); // one claim uses it, or it is cancelled, never both
        Assert.Equal(linked == 1 ? "Approved" : "Cancelled", await StateAsync(next.Clerk, id));
    }

    [Fact]
    public async Task Large_amounts_need_a_second_person_and_the_clinic_sees_nothing_until_then()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var id = await TakenAsync(desk, null, ("LASER", 1, "300000.00"));
        var before = await PublicViewAsync(desk, member, id);
        await DecideAsync(desk.Reviewer, id, Ok, "300000.00"); // the insurer pays 270,000, above its limit of 250,000
        Assert.Equal("AwaitingSecondApproval", await StateAsync(desk.Reviewer, id));
        Assert.Equal(before, await PublicViewAsync(desk, member, id));
        Assert.Equal((1, 230_000m), ((await CountedAsync(desk)).Holds, (await CountedAsync(desk)).YearLeft)); // but the insurer already counts it
        await StepAsync(desk.Reviewer, id, "confirm", Rule);
        await StepAsync(desk.SecondReviewer, id, "confirm", agreed: false);
        Assert.Equal((0, 500_000m), ((await CountedAsync(desk)).Holds, (await CountedAsync(desk)).YearLeft));
        Assert.Equal(before, await PublicViewAsync(desk, member, id));
        await StepAsync(desk.Reviewer, id, "take", Rule); // it already decided once

        await StepAsync(desk.SecondReviewer, id, "take");
        await DecideAsync(desk.SecondReviewer, id, Ok, "300000.00");
        await StepAsync(desk.SecondReviewer, id, "confirm", Rule);
        using var third = (await new World(factory).StaffAsync(desk.Insurer.Organization, StaffRole.ClaimsReviewer)).Client;
        await StepAsync(third, id, "confirm");
        Assert.Equal(("Approved", 230_000m), (await StateAsync(desk.Clerk, id), (await CountedAsync(desk, true)).YearLeft));

        // Cancelling works while the second person is asked, exactly as it does "under review".
        using var next = await OpenAsync(factory);
        var secret = await TakenAsync(next, null, ("LASER", 1, "300000.00"));
        await DecideAsync(next.Reviewer, secret, Ok, "300000.00");
        await StepAsync(next.Clerk, secret, "cancel");
        Assert.Equal(500_000m, (await CountedAsync(next)).YearLeft);
    }

    [Fact]
    public async Task After_a_refusal_another_person_decides_and_nobody_decides_about_themselves()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        var id = await TakenAsync(desk);
        await DecideAsync(desk.Reviewer, id, Ok, "0.00");
        Assert.Equal(("Refused", JsonValueKind.Null), (await StateAsync(desk.Clerk, id), (await ReadAsync(desk.Clerk, id)).GetProperty("summary").GetProperty("code").ValueKind));
        await StepAsync(desk.Clerk, id, "cancel", Conflict);
        var again = await RequestedAsync(desk);
        await StepAsync(desk.Reviewer, again, "take", Rule);
        Assert.Equal(0, Count(await desk.Reviewer.JsonAsync("/api/v1/dashboard"), "NewAuthorizations"));
        Assert.Equal(1, Count(await desk.SecondReviewer.JsonAsync("/api/v1/dashboard"), "NewAuthorizations"));
        await StepAsync(desk.SecondReviewer, again, "take");
        await StepAsync(desk.Insurer.Admin, again, "release");
        await StepAsync(desk.SecondReviewer, again, "take");
        await DecideAsync(desk.SecondReviewer, again, Ok, "20000.00");

        await StepAsync(desk.Reviewer, await RequestedAsync(desk, null, null, ("LASER", 1, "1000.00")), "take"); // another service is another question
        var me = await MemberPortalTests.UserIdAsync(desk.Reviewer);
        await OwnerAsync($"UPDATE app.insured_members SET user_id = '{me}' WHERE id = '{desk.Insurer.MemberId}'");
        await StepAsync(desk.Reviewer, await RequestedAsync(desk, null, null, ("LASER", 1, "1000.00")), "take", Rule);
    }

    [Fact]
    public async Task Database_keeps_every_rule_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        var (clinic, insurer) = (desk.Insurer.Clinic.Id, desk.Insurer.Organization.Id);
        var (clerk, reviewer, second) = (await MemberPortalTests.UserIdAsync(desk.Clerk), await MemberPortalTests.UserIdAsync(desk.Reviewer), await MemberPortalTests.UserIdAsync(desk.SecondReviewer));
        var taken = await TakenAsync(desk);
        var approved = await ApprovedAsync(desk);
        var claim = await ClaimAsync(desk, Today, ("LENS", 1, "20000.00"));
        const string denied = PostgresErrorCodes.InsufficientPrivilege;
        foreach (var sql in new[] { "UPDATE app.authorization_holds SET released_at = now()", "INSERT INTO app.authorization_holds (id) VALUES (gen_random_uuid())", "DELETE FROM app.authorizations",
            "UPDATE app.authorizations SET treatment_date = now()", "UPDATE app.authorization_decisions SET allowed = 1", "UPDATE app.authorization_lines SET quantity = 9", "SELECT app.release_lapsed_holds()",
            $"SELECT * FROM app.active_holds('{desk.Insurer.MemberId}', NULL, false)" })
        {
            await MemberPortalTests.RefusedAsync(clerk, clinic, denied, sql);
            await MemberPortalTests.RefusedAsync(reviewer, insurer, denied, sql);
        }

        // Nobody approves without a decision, gives out a code, takes a request for someone else or extends the dates.
        const string bump = "version = version + 1";
        foreach (var (who, where, sql) in new[]
        {
            (clerk, clinic, $"UPDATE app.authorizations SET state = 'Approved', code = 'DEMO-AUTH-AAAAAAAAAA', valid_from = app.today(), valid_until = app.today(), held_until = app.today() + 1, {bump} WHERE id = '{taken}'"),
            (reviewer, insurer, $"UPDATE app.authorizations SET state = 'Approved', code = 'DEMO-AUTH-AAAAAAAAAA', valid_from = app.today(), valid_until = app.today(), held_until = app.today() + 1, {bump} WHERE id = '{taken}'"),
            (second, insurer, $"UPDATE app.authorizations SET assigned_to = '{second}', {bump} WHERE id = '{taken}'"),
            (second, insurer, $"UPDATE app.authorizations SET state = 'NeedsInformation', {bump} WHERE id = '{taken}'"),
            (reviewer, insurer, $"UPDATE app.authorizations SET valid_until = valid_until + 300, held_until = held_until + 300, {bump} WHERE id = '{approved}'"),
            (clerk, clinic, $"UPDATE app.authorizations SET code = NULL, {bump} WHERE id = '{approved}'"),
            (clerk, clinic, $"INSERT INTO app.claim_authorizations (id, claim_id, authorization_id, linked_at) VALUES (gen_random_uuid(), '{claim}', '{taken}', now())"),
        })
        {
            await MemberPortalTests.RefusedAsync(who, where, "ZC003", sql);
        }

        // A claim decision written directly, without the authorization.
        await SendAsync(desk, claim);
        Assert.Equal("ZC003", await DirectAsync(desk, claim, reviewer, "20000", "2000", "18000"));

        var other = await World.OrganizationAsync(OrganizationType.Insurer);
        var stranger = await new World(factory).PersonAsync();
        await World.JoinAsync(stranger, other, StaffRole.ClaimsReviewer);
        foreach (var table in new[] { "authorizations", "authorization_lines", "authorization_decisions", "authorization_decision_lines", "authorization_confirmations", "authorization_holds", "authorization_events",
            "authorization_labels()", $"authorization_room('{approved}')", "my_authorizations()", "my_authorization_lines()", $"claim_authorized('{claim}')" })
        {
            Assert.Equal(0L, await MemberPortalTests.AskAsync(stranger.UserId, other.Id, $"SELECT count(*) FROM app.{table}"));
        }

        Assert.Equal(0L, await MemberPortalTests.AskAsync(clerk, clinic, "SELECT count(*) FROM app.authorization_holds"));
        Assert.True((long)(await MemberPortalTests.AskAsync(reviewer, insurer, "SELECT count(*) FROM app.authorization_holds"))! > 0);
    }

    [Fact]
    public async Task Each_role_does_only_its_own_part_and_everything_is_recorded()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        using var officer = (await new World(factory).StaffAsync(desk.Insurer.Organization, StaffRole.SettlementOfficer)).Client;
        using var auditor = (await new World(factory).StaffAsync(desk.Insurer.Organization, StaffRole.Auditor)).Client;
        var id = await TakenAsync(desk);
        var version = await VersionAsync(desk.Reviewer, id);
        foreach (var (client, steps) in new[] { (desk.Clerk, new[] { "take", "ask", "confirm", "release" }), (desk.Insurer.Admin, ["take", "ask", "confirm", "cancel", "answer"]), (desk.Reviewer, ["cancel", "answer"]),
            (auditor, ["take", "confirm", "cancel"]), (officer, ["take", "confirm", "cancel"]) })
        {
            foreach (var step in steps)
            {
                await StepAsync(client, id, step, HttpStatusCode.Forbidden, version: version);
            }
        }

        await StepAsync(auditor, id, "release", Rule, version: version);
        await StepAsync(desk.SecondReviewer, id, "ask", Conflict);
        await StepAsync(desk.Reviewer, id, "ask", Conflict, version: version - 1);
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(officer, $"{Root}/{id}"));
        Assert.Equal(id.ToString(), Text((await ReadAsync(auditor, id)).GetProperty("summary"), "id"));
        await DecideAsync(desk.Reviewer, id, Ok, "20000.00");
        Assert.Equal(1, Count(await desk.Clerk.JsonAsync("/api/v1/dashboard"), "AuthorizationsToUse"));

        using var refused = await desk.Reviewer.PostAsync("/api/v1/insurer-settings/authorization-days", new { days = 20 });
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        await desk.Insurer.ExpectAsync(HttpMethod.Post, "/api/v1/insurer-settings/authorization-days", new { days = 91 }, HttpStatusCode.BadRequest);
        await desk.Insurer.ExpectAsync(HttpMethod.Post, "/api/v1/insurer-settings/authorization-days", new { days = 20 }, Ok);
        Assert.Equal(20, (await desk.Reviewer.JsonAsync("/api/v1/insurer-settings/authorization-days")).GetProperty("days").GetInt32());
        Assert.Equal("250000.00", Text(await desk.Reviewer.JsonAsync("/api/v1/insurer-settings/second-approval"), "amount")); // the other setting stays
        var log = (await desk.Insurer.Admin.JsonAsync("/api/v1/audit")).GetRawText();
        Assert.Contains("30 days to 20 days", log, StringComparison.Ordinal);
        // Compared without their order: the page sorts by time, and a computer's clock can jump back between two steps.
        Assert.Equal(["authorization.decided", "authorization.taken"], (await desk.Insurer.Admin.JsonAsync("/api/v1/audit?area=authorization")).EnumerateArray().Select(a => Text(a, "action")).Order(StringComparer.Ordinal));
        Assert.DoesNotContain("fictional reason", log, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fictional reason", factory.Logs.AllText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DEMO-AUTH", factory.Logs.AllText, StringComparison.Ordinal);
    }
}
