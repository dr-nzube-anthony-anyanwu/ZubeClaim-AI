using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ZubeClaim.Infrastructure.Authorizations;
using ZubeClaim.Tests.Coverage;
using ZubeClaim.Tests.Support;
using static ZubeClaim.Tests.Support.AuthorizationDesk;

namespace ZubeClaim.Tests.Authorizations;

/// <summary>Authorization before treatment, through the API and the real database (ADR-035).</summary>
public sealed class AuthorizationTests
{
    private const HttpStatusCode Ok = HttpStatusCode.NoContent;
    private const HttpStatusCode Conflict = HttpStatusCode.Conflict;
    private const HttpStatusCode Rule = HttpStatusCode.UnprocessableEntity;
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private static readonly DateOnly Today = Insurer.Today;

    [Fact]
    public async Task From_request_to_paid_claim_the_benefit_counts_exactly_once()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        Assert.True((await desk.Insurer.AnswerAsync(service: "LENS")).GetProperty("needsAuthorization").GetBoolean());
        Assert.False((await desk.Insurer.AnswerAsync(service: "BASIC")).GetProperty("needsAuthorization").GetBoolean());

        var id = await RequestedAsync(desk, null, null, ("LENS", 2, "18000.00"));
        var seen = (await ReadAsync(desk.Clerk, id)).GetRawText();
        Assert.Contains("\"most\":null", seen, StringComparison.Ordinal); // what the plan would allow is for the insurer
        Assert.Contains("\"limitLeft\":null", seen, StringComparison.Ordinal);
        await StepAsync(desk.Reviewer, id, "take");
        await StepAsync(desk.Reviewer, id, "ask");
        await StepAsync(desk.Clerk, id, "answer");
        Assert.Equal((0, 0, 2, 500_000m), await CountedAsync(desk)); // asking sets nothing aside
        await StepAsync(desk.Reviewer, id, "take");
        var line = (await ReadAsync(desk.Reviewer, id)).GetProperty("lines")[0];
        Assert.Equal(("36000.00", "36000.00", 2), (Text(line, "most"), Text(line, "suggested"), line.GetProperty("benefit").GetProperty("unitsLeft").GetInt32()));
        await DecideAsync(desk.Reviewer, id, Rule, "36000.01");
        await DecideAsync(desk.Reviewer, id, Ok, "18000.00");

        var approved = await ReadAsync(desk.Clerk, id);
        var summary = approved.GetProperty("summary");
        Assert.Equal(("PartiallyApproved", Day(Today.AddDays(30))), (Text(summary, "state"), Text(summary, "validUntil")));
        Assert.Matches("^DEMO-AUTH-[A-HJ-NP-Z2-9]{10}$", Text(summary, "code"));
        Assert.Equal(["PartiallyApproved", "UnderReview", "Requested", "NeedsInformation", "UnderReview", "Requested"],
            approved.GetProperty("history").EnumerateArray().Select(e => Text(e, "state")).Reverse());
        Assert.Equal((1, 0, 1, 483_800m), await CountedAsync(desk));

        // Without the link the plan allows nothing, and both sides see why.
        var claim = await ClaimAsync(desk, null, ("LENS", 1, "20000.00"));
        Assert.Equal("LENS", (await desk.Clerk.JsonAsync($"/api/v1/claims/{claim}")).GetProperty("authorization").GetProperty("missing")[0].GetString());
        await SendAsync(desk, claim);
        Assert.Equal(("AuthorizationMissing", "0.00"), await LineAsync(desk.Reviewer, claim));
        await BenefitLimitTests.DecideAsync(desk.Reviewer, claim, Rule, "0.01");
        await ClaimDesk.StepAsync(desk.Reviewer, claim, "ask");

        // The clinic links it in its answer. Two pieces and a higher price do not help.
        Assert.Equal(id.ToString(), Text((await desk.Clerk.JsonAsync($"/api/v1/claims/{claim}/authorizations"))[0], "id"));
        Assert.Equal(Ok, await UseAsync(desk.Clerk, claim, id));
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{claim}/content", new { version = await ClaimDesk.VersionAsync(desk.Clerk, claim), note = (string?)null, lines = new[] { ClaimDesk.Line("LENS", "20000.00", 2), ClaimDesk.Line("LENS", "20000.00") } });
        await SendAsync(desk, claim, 2);
        Assert.Equal(("None", "18000.00"), await LineAsync(desk.Reviewer, claim));
        await BenefitLimitTests.DecideAsync(desk.Reviewer, claim, Rule, "18000.00", "0.01");
        await BenefitLimitTests.DecideAsync(desk.Reviewer, claim, Ok, "18000.00", "0.00");
        Assert.Equal((0, 1, 1, 483_800m), await CountedAsync(desk)); // the claim took the place of the hold

        await StepAsync(desk.Clerk, id, "cancel", Conflict); // it is used
        var mine = (await member.JsonAsync("/api/v1/my/authorizations"))[0];
        Assert.Equal(("PartiallyApproved", true, "18000.00", "1800.00"), (Text(mine, "state"), mine.GetProperty("isUsed").GetBoolean(),
            Text(mine.GetProperty("lines")[0], "allowed"), Text(mine.GetProperty("lines")[0], "memberPays")));
        Assert.DoesNotContain("fictional reason", mine.GetRawText(), StringComparison.OrdinalIgnoreCase); // the clinic's words stay between clinic and insurer
        foreach (var client in new[] { desk.Clerk, desk.Reviewer })
        {
            Assert.Contains((await client.JsonAsync("/api/v1/notices")).EnumerateArray(), n => n.GetProperty("authorizationId").ValueKind is JsonValueKind.String && Text(n, "authorizationId") == id.ToString());
        }
    }

    [Fact]
    public async Task Only_a_fitting_authorization_can_be_linked_and_only_to_one_claim()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        using var other = await OpenAsync(factory);
        await desk.Insurer.ExpectAsync(HttpMethod.Post, "/api/v1/insurer-settings/authorization-days", new { days = 7 }, Ok);
        var waiting = await RequestedAsync(desk);
        var id = await ApprovedAsync(desk);
        var foreign = await ApprovedAsync(other);
        var claim = await ClaimAsync(desk, Today, ("LENS", 1, "20000.00"));
        var late = await ClaimAsync(desk, Today.AddDays(8), ("LENS", 1, "20000.00")); // one day after the last authorized day
        var early = await ClaimAsync(desk, Today.AddDays(-1), ("LENS", 1, "20000.00"));

        Assert.Equal((Rule, Rule, Rule), (await UseAsync(desk.Clerk, claim, waiting), await UseAsync(desk.Clerk, late, id), await UseAsync(desk.Clerk, early, id)));
        Assert.Equal((Rule, Rule), (await UseAsync(desk.Clerk, claim, foreign), await UseAsync(desk.Clerk, claim, Guid.NewGuid()))); // someone else's looks like none
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(other.Clerk, $"{Root}/{id}"));
        Assert.Equal(0, (await desk.Clerk.JsonAsync($"/api/v1/claims/{late}/authorizations")).GetArrayLength());

        Assert.Equal(Ok, await UseAsync(desk.Clerk, claim, id));
        var second = await ClaimAsync(desk, Today, ("LENS", 1, "20000.00"));
        Assert.Equal(Conflict, await UseAsync(desk.Clerk, second, id));
        await StepAsync(desk.Clerk, id, "cancel", Conflict);
        await ClaimDesk.StepAsync(desk.Clerk, claim, "cancel"); // a cancelled draft gives it back
        Assert.Equal(Ok, await UseAsync(desk.Clerk, second, id));
        Assert.Equal(Conflict, await UseAsync(desk.Clerk, claim, id, remove: true)); // only the claim that has it can give it back
        Assert.Equal(Ok, await UseAsync(desk.Clerk, second, id, remove: true));
        await StepAsync(desk.Clerk, id, "cancel");
        Assert.Equal((0, 0, 2, 500_000m), await CountedAsync(desk));
        Assert.Equal(Rule, await UseAsync(desk.Clerk, second, id));
        await SendAsync(desk, second);
        Assert.Equal(Conflict, await UseAsync(desk.Clerk, second, id, remove: true)); // submitted content is final
    }

    [Fact]
    public async Task Late_and_invalid_requests()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        const string why = "The eye needed care at once.";
        async Task<HttpStatusCode> Try(DateOnly date, string? late, params (string, int, string)[] services)
        {
            using var response = await AskAsync(desk.Clerk, await CheckAsync(desk, date), Guid.NewGuid(), late, services.Length == 0 ? [("LENS", 1, "20000.00")] : services);
            return response.StatusCode;
        }

        Assert.Equal((Rule, Rule, Rule, HttpStatusCode.Created), (await Try(Today.AddDays(-3), null), await Try(Today, why), await Try(Today.AddDays(-20), why), await Try(Today, null)));
        Assert.Equal((Rule, Rule, Rule, Rule), (await Try(Today, null, ("BASIC", 1, "5000.00")), await Try(Today, null, ("UNKNOWN", 1, "5000.00")),
            await Try(Today, null, ("LENS", 1, "5000.00"), ("LENS", 1, "5000.00")), await Try(Today.AddDays(40), null)));

        var id = await RequestedAsync(desk, Today.AddDays(-3), why);
        await StepAsync(desk.Reviewer, id, "take");
        await DecideAsync(desk.Reviewer, id, Ok, "20000.00");
        var summary = (await ReadAsync(desk.Clerk, id)).GetProperty("summary");
        Assert.Equal((true, false, Day(Today.AddDays(-3)), Day(Today.AddDays(14))),
            (summary.GetProperty("isLate").GetBoolean(), summary.GetProperty("isExpired").GetBoolean(), Text(summary, "validUntil"), Text(summary, "claimBy")));
        Assert.Equal(Ok, await UseAsync(desk.Clerk, await ClaimAsync(desk, Today.AddDays(-3), ("LENS", 1, "20000.00")), id));

        // The same request twice is one request; the key for something else is refused.
        var (check, key) = (await CheckAsync(desk), Guid.NewGuid());
        var twice = await Task.WhenAll(Enumerable.Range(0, 3).Select(async _ =>
        {
            using var response = await AskAsync(desk.Clerk, check, key, null, ("LENS", 1, "20000.00"));
            return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid();
        }));
        Assert.Single(twice.Distinct());
        using var reused = await AskAsync(desk.Clerk, await CheckAsync(desk), key, null, ("LENS", 1, "20000.00"));
        Assert.Equal(Conflict, reused.StatusCode);
        using var stranger = await OpenAsync(factory);
        using var foreign = await AskAsync(stranger.Clerk, check, Guid.NewGuid(), null, ("LENS", 1, "20000.00"));
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(0, (await stranger.Clerk.JsonAsync($"{Root}/services/{check}")).GetArrayLength());
        Assert.Equal(["LASER", "LENS"], (await desk.Clerk.JsonAsync($"{Root}/services/{check}")).EnumerateArray().Select(s => Text(s, "code")));
    }

    [Fact]
    public async Task An_unused_hold_ends_by_itself_and_a_claim_sent_in_time_keeps_it()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        await desk.Insurer.ExpectAsync(HttpMethod.Post, "/api/v1/insurer-settings/second-approval", new { amount = "1000.00" }, Ok);
        async Task<Guid> Approve()
        {
            var made = await TakenAsync(desk);
            await DecideAsync(desk.Reviewer, made, Ok, "20000.00");
            await StepAsync(desk.SecondReviewer, made, "confirm");
            return made;
        }

        var (unused, used) = (await Approve(), await Approve());
        Assert.Equal((2, 0, 0, 464_000m), await CountedAsync(desk));
        var claim = await ClaimAsync(desk, Today, ("LENS", 1, "20000.00"));
        Assert.Equal(Ok, await UseAsync(desk.Clerk, claim, used));
        await SendAsync(desk, claim);
        // Time passes: both holds are now past their last day, but one belongs to a claim that was sent in time.
        await OwnerAsync($"UPDATE app.authorization_holds SET held_until = '{Today.AddDays(-1):yyyy-MM-dd}' WHERE member_id = '{desk.Insurer.MemberId}'");
        Assert.Equal((1, 0, 1, 482_000m), await CountedAsync(desk)); // no clean-up was needed
        Assert.Equal(("None", "20000.00"), await LineAsync(desk.Reviewer, claim));

        // A decision that waits for a second person takes the place of the hold; sent back, the hold is there again.
        using (var decided = await ClaimDesk.DecideAsync(desk.Reviewer, claim, "MeetsPlan", null, "20000.00"))
        {
            Assert.Equal(Ok, decided.StatusCode);
        }

        Assert.Equal((0, 1, 1, 482_000m), await CountedAsync(desk));
        Assert.Equal((1, 0, 1, 482_000m), await CountedAsync(desk, true)); // seen from outside nothing changed
        await ClaimDesk.ExpectAsync(desk.SecondReviewer, $"{claim}/confirm", new { version = await ClaimDesk.VersionAsync(desk.SecondReviewer, claim), agreed = false, note = "Please look again." });
        Assert.Equal((1, 0, 1, 482_000m), await CountedAsync(desk));

        await factory.Services.GetRequiredService<HoldCleaner>().RunOnceAsync(Cancel);
        Assert.Equal((true, false), ((bool)(await HoldAsync(unused, "released_at IS NOT NULL"))!, (bool)(await HoldAsync(used, "released_at IS NOT NULL"))!));
        var late = await ClaimAsync(desk, Today, ("LENS", 1, "20000.00"));
        Assert.Equal(Ok, await UseAsync(desk.Clerk, late, unused)); // still authorized, but nothing is set aside any more
        await SendAsync(desk, late);
        Assert.Equal((1, 0, 1, 482_000m), await CountedAsync(desk));
    }

    [Fact]
    public async Task Holds_count_towards_the_year_for_claims_and_for_other_requests()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await OpenAsync(factory);
        await desk.Insurer.ExpectAsync(HttpMethod.Post, "/api/v1/insurer-settings/second-approval", new { amount = "900000.00" }, Ok);
        var first = await TakenAsync(desk, null, ("LASER", 1, "300000.00"));
        var second = await TakenAsync(desk, null, ("LASER", 1, "300000.00"));
        await DecideAsync(desk.Reviewer, first, Ok, "300000.00");
        await DecideAsync(desk.Reviewer, second, Rule, "300000.00"); // 270,000 of 500,000 are set aside
        Assert.Equal("230000.00", Text(await ReadAsync(desk.Reviewer, second), "limitLeft"));
        var claim = await BenefitLimitTests.UnderReviewAsync(desk, Today, ("CONSULT", 20, "15000.00"));
        Assert.Equal("230000.00", Text(await desk.Reviewer.JsonAsync($"/api/v1/claims/{claim}"), "limitLeft"));
        await BenefitLimitTests.DecideAsync(desk.Reviewer, claim, Rule, "300000.00");
        await StepAsync(desk.Clerk, first, "cancel");
        using var decided = await ClaimDesk.DecideAsync(desk.Reviewer, claim, "MeetsPlan", null, "300000.00");
        Assert.Equal(Ok, decided.StatusCode);
    }
}
