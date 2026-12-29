using System.Net;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Portals;

public sealed class InsightTests
{
    [Fact]
    public async Task Home_page_numbers_are_real_and_stay_inside_the_organization()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        using var other = await ClaimDesk.OpenAsync(factory);
        await other.SubmittedAsync();

        await desk.Claims.DraftAsync();
        await desk.Claims.SubmittedAsync();
        var large = await desk.Claims.UnderReviewAsync(ClaimDesk.Line(quantity: 20));
        using var decided = await ClaimDesk.DecideAsync(desk.Claims.Reviewer, large, "MeetsPlan", null, "300000.00");
        var paid = await desk.ApprovedAsync();
        await FinanceDesk.StepAsync(desk.Second, await desk.PreparedAsync(paid), "authorize");
        var ready = await desk.ApprovedAsync();

        var clinic = await desk.Claims.Clerk.JsonAsync("/api/v1/dashboard");
        Assert.Equal((1, 2, 1), (Count(clinic, "Drafts"), Count(clinic, "WithInsurer"), Count(clinic, "AwaitingPayment"))); // the large decision stays hidden
        Assert.Equal("13500.00", MemberDesk.Tile(clinic, "Paid").GetProperty("amount").GetString());
        var decider = await desk.Claims.Reviewer.JsonAsync("/api/v1/dashboard");
        var second = await desk.Claims.SecondReviewer.JsonAsync("/api/v1/dashboard");
        Assert.Equal((1, 0), (Count(decider, "NewClaims"), Count(decider, "SecondApprovals"))); // nobody confirms their own decision
        Assert.Equal(1, Count(second, "SecondApprovals"));
        var officer = MemberDesk.Tile(await desk.First.JsonAsync("/api/v1/dashboard"), "ReadyToPay");
        Assert.Equal((1, "13500.00"), (officer.GetProperty("count").GetInt32(), officer.GetProperty("amount").GetString()));

        var settlement = await desk.PreparedAsync(ready);
        Assert.Equal(0, Count(await desk.First.JsonAsync("/api/v1/dashboard"), "ToAuthorize"));
        Assert.Equal(1, Count(await desk.Second.JsonAsync("/api/v1/dashboard"), "ToAuthorize"));
        await FinanceDesk.StepAsync(desk.Second, settlement, "authorize");
        var insurer = await desk.Claims.Insurer.Admin.JsonAsync("/api/v1/dashboard");
        Assert.Equal((1, 1, 2), (Count(insurer, "Members"), Count(insurer, "EnrolledToday"), Count(insurer, "OpenClaims")));
        Assert.Equal("27000.00", MemberDesk.Tile(insurer, "Paid").GetProperty("amount").GetString());

        var neighbour = await other.Clerk.JsonAsync("/api/v1/dashboard");
        Assert.Equal((1, 0), (Count(neighbour, "WithInsurer"), Count(neighbour, "Paid")));
    }

    [Fact]
    public async Task Activity_record_is_for_administrators_and_auditors_of_that_organization()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await ClaimDesk.OpenAsync(factory);
        using var other = await Insurer.CreateAsync(factory);
        var (auditorClient, _, _) = await new World(factory).StaffAsync(desk.Insurer.Organization, StaffRole.Auditor);
        using var auditor = auditorClient;
        using var member = await MemberDesk.JoinAsync(factory, desk.Insurer);
        var id = await desk.UnderReviewAsync();
        using var decided = await ClaimDesk.DecideAsync(desk.Reviewer, id, "ServiceNotCovered", "Not covered by this plan.", "0.00");
        Assert.Equal(HttpStatusCode.NoContent, await MemberDesk.AppealAsync(member, id));
        await desk.Insurer.ExpectAsync(HttpMethod.Post, "/api/v1/insurer-settings/second-approval", new { amount = "300000.00" }, HttpStatusCode.NoContent);

        var record = await auditor.JsonAsync("/api/v1/audit");
        var lines = record.EnumerateArray().ToDictionary(l => l.GetProperty("action").GetString()! + l.GetProperty("at").GetString());
        var changed = lines.Values.Single(l => l.GetProperty("action").GetString() == "settings.second_approval_changed");
        Assert.Equal("NGN 250000.00 to NGN 300000.00", changed.GetProperty("detail").GetString());
        Assert.Equal("Fictional Person", changed.GetProperty("who").GetString());
        Assert.Equal("An insured member", lines.Values.Single(l => l.GetProperty("action").GetString() == "claim.appealed_by_member").GetProperty("who").GetString());
        foreach (var hidden in new[] { desk.Insurer.MemberNumber, "Not covered by this plan", "look at this again", "@people.example" })
        {
            Assert.DoesNotContain(hidden, record.GetRawText(), StringComparison.Ordinal);
        }

        // Older pages continue where the last one stopped, and one area can be chosen.
        var first = record.EnumerateArray().First().GetProperty("at").GetString()!;
        Assert.Equal(record.GetArrayLength() - 1, (await auditor.JsonAsync($"/api/v1/audit?before={Uri.EscapeDataString(first)}")).GetArrayLength());
        Assert.All((await auditor.JsonAsync("/api/v1/audit?area=claim")).EnumerateArray(),
            l => Assert.StartsWith("claim.", l.GetProperty("action").GetString(), StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await auditor.StatusAsync("/api/v1/audit?area=100%25"));

        Assert.Equal(HttpStatusCode.Forbidden, await desk.Reviewer.StatusAsync("/api/v1/audit"));
        Assert.Equal(HttpStatusCode.Forbidden, await desk.Clerk.StatusAsync("/api/v1/audit"));
        Assert.DoesNotContain("NGN 250000.00", (await other.Admin.JsonAsync("/api/v1/audit")).GetRawText(), StringComparison.Ordinal);
    }

    private static int Count(System.Text.Json.JsonElement dashboard, string key) => MemberDesk.Tile(dashboard, key).GetProperty("count").GetInt32();
}
