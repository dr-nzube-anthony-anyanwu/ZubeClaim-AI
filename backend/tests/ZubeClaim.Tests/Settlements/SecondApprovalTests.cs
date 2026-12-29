using System.Net;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Settlements;

public sealed class SecondApprovalTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Large_decision_waits_for_another_reviewer_and_stays_hidden_from_the_clinic()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var id = await desk.Claims.UnderReviewAsync(ClaimDesk.Line(quantity: 20)); // the insurer would pay 270,000
        using var decided = await ClaimDesk.DecideAsync(desk.Claims.Reviewer, id, "MeetsPlan", "Large but correct.", "300000.00");
        Assert.Equal(HttpStatusCode.NoContent, decided.StatusCode);

        Assert.Equal("AwaitingSecondApproval", await ClaimDesk.StateAsync(desk.Claims.Reviewer, id));
        var clinic = await desk.Claims.Clerk.JsonAsync($"/api/v1/claims/{id}");
        Assert.Equal(("UnderReview", 0), (clinic.GetProperty("state").GetString(), clinic.GetProperty("decisions").GetArrayLength()));
        Assert.DoesNotContain("Large but correct", clinic.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("SecondApproval\"", clinic.GetProperty("history").ToString(), StringComparison.Ordinal);
        using (var payment = await desk.First.PostAsync("/api/v1/settlements", new { claimId = id }))
        {
            Assert.Equal(HttpStatusCode.NotFound, payment.StatusCode);
        }

        await ConfirmAsync(desk.Claims.Reviewer, id, true, HttpStatusCode.UnprocessableEntity); // not your own decision
        await ConfirmAsync(desk.Claims.SecondReviewer, id, true);
        clinic = await desk.Claims.Clerk.JsonAsync($"/api/v1/claims/{id}");
        Assert.Equal(("Approved", 1), (clinic.GetProperty("state").GetString(), clinic.GetProperty("decisions").GetArrayLength()));
        Assert.False(clinic.GetProperty("decisions")[0].GetProperty("needsSecondApproval").GetBoolean()); // an internal matter
        Assert.Equal("Paid", await FinanceDesk.StepAsync(desk.Second, await desk.PreparedAsync(id), "authorize"));
    }

    [Fact]
    public async Task Second_reviewer_can_send_it_back_and_the_new_decision_needs_two_people_again()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var id = await desk.Claims.UnderReviewAsync(ClaimDesk.Line(quantity: 20));
        using var first = await ClaimDesk.DecideAsync(desk.Claims.Reviewer, id, "MeetsPlan", null, "300000.00");
        await ConfirmAsync(desk.Claims.SecondReviewer, id, false, HttpStatusCode.UnprocessableEntity, note: null); // say why
        await ConfirmAsync(desk.Claims.SecondReviewer, id, false);
        await using (var database = World.SetupDatabase())
        {
            Assert.False(await database.BenefitReservations.AnyAsync(r => r.ClaimId == id && r.ReleasedAt == null, Cancel));
        }

        await ClaimDesk.StepAsync(desk.Claims.Reviewer, id, "take", HttpStatusCode.UnprocessableEntity);
        await ClaimDesk.StepAsync(desk.Claims.SecondReviewer, id, "take");
        using var second = await ClaimDesk.DecideAsync(desk.Claims.SecondReviewer, id, "MeetsPlan", null, "300000.00");
        await ConfirmAsync(desk.Claims.SecondReviewer, id, true, HttpStatusCode.UnprocessableEntity);
        await ConfirmAsync(desk.Claims.Reviewer, id, true);
        Assert.Equal("Approved", await ClaimDesk.StateAsync(desk.Claims.Clerk, id));
        Assert.Equal(1, (await desk.Claims.Clerk.JsonAsync($"/api/v1/claims/{id}")).GetProperty("decisions").GetArrayLength()); // only the one that counts
    }

    [Fact]
    public async Task Administrator_sets_the_amount_and_exactly_that_amount_needs_one_reviewer()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        const string path = "/api/v1/insurer-settings/second-approval";
        Assert.Equal("250000.00", (await desk.Claims.Reviewer.JsonAsync(path)).GetProperty("amount").GetString());
        using (var refused = await desk.Claims.Reviewer.PostAsync(path, new { amount = "999999999" }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        }

        using var changed = await desk.Claims.Insurer.Admin.PostAsync(path, new { amount = "13500.00" });
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        var exact = await desk.ApprovedAsync("15000.00"); // 13,500.00
        Assert.Equal("Approved", await ClaimDesk.StateAsync(desk.Claims.Reviewer, exact));
        var above = await desk.Claims.UnderReviewAsync(ClaimDesk.Line(price: "7500.01", quantity: 2)); // 13,500.02
        using var decided = await ClaimDesk.DecideAsync(desk.Claims.Reviewer, above, "MeetsPlan", null, "15000.02");
        Assert.Equal("AwaitingSecondApproval", await ClaimDesk.StateAsync(desk.Claims.Reviewer, above));
    }

    [Fact]
    public async Task Appeal_of_a_large_decision_needs_two_new_reviewers()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var id = await desk.Claims.UnderReviewAsync(ClaimDesk.Line(quantity: 20, price: "16000.00"));
        using var decided = await ClaimDesk.DecideAsync(desk.Claims.Reviewer, id, "PriceAbovePlan", "Above the plan's price.", "300000.00");
        await ConfirmAsync(desk.Claims.SecondReviewer, id, true);
        await ClaimDesk.StepAsync(desk.Claims.Clerk, id, "appeal");
        await ClaimDesk.StepAsync(desk.Claims.Reviewer, id, "take", HttpStatusCode.UnprocessableEntity);
        await ClaimDesk.StepAsync(desk.Claims.SecondReviewer, id, "take", HttpStatusCode.UnprocessableEntity);
        var (thirdClient, _, _) = await new World(factory).StaffAsync(desk.Claims.Insurer.Organization, StaffRole.ClaimsReviewer);
        using var third = thirdClient;
        await ClaimDesk.StepAsync(third, id, "take");
        using var again = await ClaimDesk.DecideAsync(third, id, "PriceAbovePlan", "Above the plan's price.", "300000.00");
        // Neither earlier reviewer may confirm the new decision, or block it by sending it back.
        foreach (var earlier in new[] { desk.Claims.Reviewer, desk.Claims.SecondReviewer })
        {
            await ConfirmAsync(earlier, id, true, HttpStatusCode.UnprocessableEntity);
            await ConfirmAsync(earlier, id, false, HttpStatusCode.UnprocessableEntity);
        }

        var (fourthClient, _, _) = await new World(factory).StaffAsync(desk.Claims.Insurer.Organization, StaffRole.ClaimsReviewer);
        using var fourth = fourthClient;
        await ConfirmAsync(fourth, id, true);
    }

    private static async Task ConfirmAsync(SecureClient client, Guid id, bool agreed,
        HttpStatusCode expected = HttpStatusCode.NoContent, string? note = "A fictional explanation.") =>
        await ClaimDesk.ExpectAsync(client, $"{id}/confirm", new { version = await ClaimDesk.VersionAsync(client, id), agreed, note }, expected);
}
