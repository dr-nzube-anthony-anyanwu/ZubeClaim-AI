using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Assistants;

[Collection("Model limits")]
public sealed class QuestionTests : IAsyncLifetime
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await SummaryTests.OwnerAsync("DELETE FROM app.model_calls; UPDATE app.model_limits SET calls_per_day = 40, usd_per_day = 0.05, usd_in_total = 0.20");
    public ValueTask DisposeAsync() => InitializeAsync();

    [Fact]
    public async Task Totals_are_right_and_belong_to_one_organization()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        using var other = await ClaimDesk.OpenAsync(factory);
        await other.SubmittedAsync();
        var paid = await desk.ApprovedAsync();
        await FinanceDesk.StepAsync(desk.Second, await desk.PreparedAsync(paid), "authorize");
        var refused = await desk.Claims.UnderReviewAsync();
        using (await ClaimDesk.DecideAsync(desk.Claims.Reviewer, refused, "ServiceNotCovered", "Not covered by this plan.", "0.00"))
        {
            await ClaimDesk.StepAsync(desk.Claims.Clerk, refused, "appeal");
        }

        var (clinicClient, _, _) = await new World(factory).StaffAsync(desk.Claims.Insurer.Clinic, StaffRole.ProviderAdmin);
        using var clinic = clinicClient;
        foreach (var person in new[] { desk.Claims.Insurer.Admin, clinic })
        {
            Assert.Equal("2", await AskAsync(person, "How many claims this month?"));
            Assert.Equal("1", await AskAsync(person, "How many claims were approved today?"));
            Assert.Equal("1", await AskAsync(person, "How many claims were refused this year?"));
            Assert.Equal("1", await AskAsync(person, "How many appeals?"));
            Assert.Equal("1", await AskAsync(person, "How many claims are open?"));
            Assert.Equal("13500.00", await AskAsync(person, "How much was paid?"));
            Assert.Equal("30000.00", await AskAsync(person, "How much was claimed this month?"));
            Assert.Equal("0.0", await AskAsync(person, "How long do decisions take?"));
            Assert.Equal("0", await AskAsync(person, "How many claims last month?"));
        }

        Assert.Equal("1", await AskAsync(other.Insurer.Admin, "How many claims this month?"));
        Assert.Empty(factory.Model.Seen);
    }

    [Fact]
    public async Task Model_may_only_choose_from_the_list_and_sees_only_known_words()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        const string odd = "Could Mr Okafor tell us whether many claims got turned away?";
        Assert.False((await SendAsync(insurer.Admin, odd)).GetProperty("understood").GetBoolean()); // without a model: pick from the list

        factory.Model.Reply = _ => """{"metric":"ClaimsRefused","period":"AllTime"}""";
        var answer = await SendAsync(insurer.Admin, odd);
        Assert.Equal((true, "ClaimsRefused", "0"), (answer.GetProperty("understoodByModel").GetBoolean(), answer.GetProperty("metric").GetString(), answer.GetProperty("value").GetString()));
        Assert.DoesNotContain("Okafor", Assert.Single(factory.Model.Seen).Content, StringComparison.OrdinalIgnoreCase);

        foreach (var bad in new[] { """{"metric":"None","period":"AllTime"}""", """{"metric":"DROP TABLE claims","period":"AllTime"}""", """{"metric":"3","period":"0"}""", "[]", "Sure! The answer is 5." })
        {
            factory.Model.Reply = _ => bad;
            Assert.False((await SendAsync(insurer.Admin, odd)).GetProperty("understood").GetBoolean());
        }
    }

    [Fact]
    public async Task Private_details_and_the_wrong_roles_are_stopped_before_anything_is_sent()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        factory.Model.Reply = _ => """{"metric":"ClaimsReceived","period":"AllTime"}""";
        using var desk = await FinanceDesk.OpenAsync(factory);
        using var member = await MemberDesk.JoinAsync(factory, desk.Claims.Insurer);
        using (var refused = await desk.Claims.Insurer.Admin.PostAsync("/api/v1/questions", new { text = $"What about {desk.Claims.Insurer.MemberNumber}?" }))
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        }

        foreach (var client in new[] { desk.Claims.Clerk, desk.Claims.Reviewer, desk.First, member })
        {
            using var asked = await client.PostAsync("/api/v1/questions", new { text = "Tell me something unusual about us" });
            using var measured = await client.PostAsync("/api/v1/questions/measure", new { metric = "AmountPaid", period = "AllTime" });
            Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (asked.StatusCode, measured.StatusCode));
        }

        Assert.Empty(factory.Model.Seen);
    }

    private static async Task<string?> AskAsync(SecureClient client, string text)
    {
        var answer = await SendAsync(client, text);
        Assert.True(answer.GetProperty("understood").GetBoolean(), text);
        return answer.GetProperty("value").GetString();
    }

    private static async Task<JsonElement> SendAsync(SecureClient client, string text)
    {
        using var response = await client.PostAsync("/api/v1/questions", new { text });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Cancel);
    }
}
