using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Claims;

public sealed class ClaimLifeTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Claim_goes_through_question_new_version_decision_and_appeal()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await desk.SubmittedAsync(ClaimDesk.Line(price: "20000.00"));
        Assert.Equal("Submitted", await ClaimDesk.StateAsync(desk.Reviewer, id));

        await ClaimDesk.StepAsync(desk.Reviewer, id, "take");
        await ClaimDesk.StepAsync(desk.Reviewer, id, "ask");
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/content", new
        {
            version = await ClaimDesk.VersionAsync(desk.Clerk, id),
            note = "Corrected as asked.",
            lines = new[] { ClaimDesk.Line(price: "20000.00"), ClaimDesk.Line("COSMETIC", "500.00") },
        });

        // While the clinic is still working, the insurer sees only what was submitted.
        Assert.Equal(1, (await desk.Reviewer.JsonAsync($"/api/v1/claims/{id}")).GetProperty("revisions").GetArrayLength());
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/submit", new { revision = 2 });
        var claim = await desk.Reviewer.JsonAsync($"/api/v1/claims/{id}");
        Assert.Equal(["20000.00", "20500.00"], claim.GetProperty("revisions").EnumerateArray().Select(r => r.GetProperty("total").GetString()));
        Assert.Equal(["15000.00", "0.00"], claim.GetProperty("revisions")[1].GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("most").GetString()));

        await ClaimDesk.StepAsync(desk.Reviewer, id, "take");
        using (var tooMuch = await ClaimDesk.DecideAsync(desk.Reviewer, id, "PriceAbovePlan", "Above the plan's price.", "15000.01", "0"))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, tooMuch.StatusCode);
        }

        using var decided = await ClaimDesk.DecideAsync(desk.Reviewer, id, "PriceAbovePlan", "Above the plan's price.", "10000.00", "0");
        Assert.Equal(HttpStatusCode.NoContent, decided.StatusCode);
        Assert.Equal("PartiallyApproved", await ClaimDesk.StateAsync(desk.Clerk, id));

        await ClaimDesk.StepAsync(desk.Clerk, id, "appeal");
        await ClaimDesk.StepAsync(desk.Reviewer, id, "take", HttpStatusCode.UnprocessableEntity); // the first reviewer may not
        await ClaimDesk.StepAsync(desk.SecondReviewer, id, "take");
        using var second = await ClaimDesk.DecideAsync(desk.SecondReviewer, id, "PriceAbovePlan", "The plan allows more.", "15000.00", "0");
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);

        var final = await desk.Clerk.JsonAsync($"/api/v1/claims/{id}");
        Assert.Equal(["10000.00", "15000.00"], final.GetProperty("decisions").EnumerateArray().Select(d => d.GetProperty("allowed").GetString()));
        Assert.Equal(("1500.00", "13500.00"), (final.GetProperty("decisions")[1].GetProperty("memberPays").GetString(), final.GetProperty("decisions")[1].GetProperty("insurerPays").GetString()));
        Assert.Equal(["Draft", "Submitted", "UnderReview", "NeedsInformation", "Resubmitted", "UnderReview", "PartiallyApproved", "AppealPending", "UnderReview", "PartiallyApproved"],
            final.GetProperty("history").EnumerateArray().Select(e => e.GetProperty("state").GetString()));

        // The clinic learns the outcome, but not the plan's price list or who reviewed it.
        Assert.All(final.GetProperty("revisions")[1].GetProperty("lines").EnumerateArray(), l => Assert.Equal(JsonValueKind.Null, l.GetProperty("most").ValueKind));
        Assert.Equal(JsonValueKind.Null, final.GetProperty("limitLeft").ValueKind);

        await using var database = World.SetupDatabase();
        var held = await database.BenefitReservations.AsNoTracking().Where(r => r.ClaimId == id).OrderBy(r => r.CreatedAt).ToListAsync(Cancel);
        Assert.Equal([(9000m, true), (13500m, false)], held.Select(r => (r.Amount, r.ReleasedAt is not null)));
        Assert.True(await database.AuditEvents.CountAsync(a => a.SubjectId == id, Cancel) >= 9);
    }

    [Fact]
    public async Task Steps_cannot_be_skipped_or_taken_by_the_wrong_side()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var draft = await desk.DraftAsync();
        Assert.Equal(HttpStatusCode.NotFound, await desk.Reviewer.StatusAsync($"/api/v1/claims/{draft}")); // drafts are private
        await ClaimDesk.StepAsync(desk.Clerk, draft, "appeal", HttpStatusCode.Conflict);
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{draft}/take", new { version = 2 }, HttpStatusCode.Forbidden);

        var id = await desk.SubmittedAsync();
        await ClaimDesk.StepAsync(desk.Clerk, id, "cancel", HttpStatusCode.Conflict);
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/content", new { version = await ClaimDesk.VersionAsync(desk.Clerk, id), lines = new[] { ClaimDesk.Line() } }, HttpStatusCode.Conflict);
        using (var early = await ClaimDesk.DecideAsync(desk.Reviewer, id, "MeetsPlan", null, "15000.00"))
        {
            Assert.Equal(HttpStatusCode.Conflict, early.StatusCode); // not taken yet
        }

        await ClaimDesk.StepAsync(desk.Reviewer, id, "take");
        await ClaimDesk.StepAsync(desk.SecondReviewer, id, "take", HttpStatusCode.Conflict);
        using (var other = await ClaimDesk.DecideAsync(desk.SecondReviewer, id, "MeetsPlan", null, "15000.00"))
        {
            Assert.Equal(HttpStatusCode.Conflict, other.StatusCode); // someone else holds it
        }

        await ClaimDesk.ExpectAsync(desk.Reviewer, $"{id}/ask", new { version = 1, message = "An old screen." }, HttpStatusCode.Conflict);
        await ClaimDesk.StepAsync(desk.Insurer.Admin, id, "release");
        await ClaimDesk.StepAsync(desk.SecondReviewer, id, "take");
        using var decided = await ClaimDesk.DecideAsync(desk.SecondReviewer, id, "MeetsPlan", null, "15000.00");
        Assert.Equal(HttpStatusCode.NoContent, decided.StatusCode);
        await ClaimDesk.StepAsync(desk.Clerk, id, "appeal", HttpStatusCode.Conflict); // fully approved
    }

    [Fact]
    public async Task Sending_twice_creates_and_submits_once()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var check = await desk.CheckAsync();
        var key = Guid.NewGuid();
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => desk.CreateAsync(check, key)));
        var ids = await Task.WhenAll(answers.Select(async a => (await a.Content.ReadFromJsonAsync<JsonElement>(Cancel)).GetProperty("id").GetGuid()));
        var id = Assert.Single(ids.Distinct());
        using var reused = await desk.CreateAsync(await desk.CheckAsync(), key);
        Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);

        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/submit", new { revision = 1 }, HttpStatusCode.UnprocessableEntity); // nothing on it yet
        await ClaimDesk.ExpectAsync(desk.Clerk, $"{id}/content", new { version = 1, lines = new[] { ClaimDesk.Line() } });
        var submits = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => desk.Clerk.PostAsync($"/api/v1/claims/{id}/submit", new { revision = 1 })));
        Assert.All(submits, s => Assert.Equal(HttpStatusCode.NoContent, s.StatusCode));
        var history = (await desk.Clerk.JsonAsync($"/api/v1/claims/{id}")).GetProperty("history").EnumerateArray().Select(e => e.GetProperty("state").GetString());
        Assert.Equal(["Draft", "Submitted"], history);
        foreach (var response in answers.Concat(submits))
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task Two_decisions_at_once_leave_exactly_one()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await desk.UnderReviewAsync();

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => i % 2 == 0
            ? ClaimDesk.DecideAsync(desk.Reviewer, id, "MeetsPlan", null, "15000.00")
            : ClaimDesk.DecideAsync(desk.Reviewer, id, "MissingEvidence", "No report attached.", "0")));

        Assert.Equal(1, answers.Count(a => a.StatusCode is HttpStatusCode.NoContent));
        Assert.Equal(1, (await desk.Reviewer.JsonAsync($"/api/v1/claims/{id}")).GetProperty("decisions").GetArrayLength());
        foreach (var answer in answers)
        {
            answer.Dispose();
        }
    }

    [Fact]
    public async Task Reviewers_approving_together_cannot_pass_the_yearly_limit()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        // The limit is NGN 500,000. Each claim would set aside 20 x 13,500 = 270,000, so only one fits.
        var first = await desk.UnderReviewAsync(ClaimDesk.Line(quantity: 20));
        var second = await desk.SubmittedAsync(ClaimDesk.Line(quantity: 20));
        await ClaimDesk.StepAsync(desk.SecondReviewer, second, "take");

        var answers = await Task.WhenAll(
            ClaimDesk.DecideAsync(desk.Reviewer, first, "MeetsPlan", null, "300000.00"),
            ClaimDesk.DecideAsync(desk.SecondReviewer, second, "MeetsPlan", null, "300000.00"));

        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.UnprocessableEntity], answers.Select(a => a.StatusCode).Order());
        var refused = answers.Single(a => a.StatusCode is HttpStatusCode.UnprocessableEntity);
        Assert.Contains("yearly limit", await refused.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        await using var database = World.SetupDatabase();
        Assert.Equal(270_000m, await database.BenefitReservations.Where(r => r.MemberId == desk.Insurer.MemberId && r.ReleasedAt == null).SumAsync(r => r.Amount, Cancel));
        Assert.Equal(1, await database.ClaimDecisions.CountAsync(d => d.ClaimId == first || d.ClaimId == second, Cancel)); // the refused one left nothing behind
        foreach (var answer in answers)
        {
            answer.Dispose();
        }
    }

    [Fact]
    public async Task Notices_reach_the_other_side_without_personal_details()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        var id = await desk.UnderReviewAsync();

        var insurer = await desk.Reviewer.JsonAsync("/api/v1/notices");
        var clinic = await desk.Clerk.JsonAsync("/api/v1/notices");
        Assert.Equal("Submitted", Assert.Single(insurer.EnumerateArray()).GetProperty("state").GetString());
        var notice = Assert.Single(clinic.EnumerateArray());
        Assert.Equal(["authorizationId", "authorizationState", "claimId", "createdAt", "id", "isRead", "state"], notice.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal(id, notice.GetProperty("claimId").GetGuid());

        var path = $"/api/v1/notices/{notice.GetProperty("id").GetGuid()}/read";
        using var stranger = await desk.Reviewer.PostAsync(path);
        using var owner = await desk.Clerk.PostAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, stranger.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, owner.StatusCode);
    }
}
