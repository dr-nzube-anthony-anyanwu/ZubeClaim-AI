using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ZubeClaim.Application.Assistants;
using ZubeClaim.Infrastructure.Assistants;

namespace ZubeClaim.Tests.Assistants;

/// <summary>Uses a pretend server. Nothing here reaches the internet, and the key is made up.</summary>
public sealed class OpenRouterGatewayTests : IDisposable
{
    private const string Key = "sk-or-v1-made-up-key-for-tests-only-000";
    private const string Good = """{"model":"test/cheap-1","provider":"Test Company","choices":[{"finish_reason":"stop","message":{"content":"{\"ok\":true}"}}],"usage":{"prompt_tokens":900,"completion_tokens":200,"cost":0.00019}}""";
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private readonly string _keyFile = Path.GetTempFileName();
    private readonly ModelRequest _request = new(ModelRoute.Normal, "Instructions", "Facts:\nF1: The claim has 1 service.", "claim_summary", """{"type":"object"}""", 500);

    public OpenRouterGatewayTests() => File.WriteAllText(_keyFile, Key + "\n");

    [Fact]
    public async Task Request_goes_to_one_address_with_every_protection()
    {
        var server = new PretendServer(HttpStatusCode.OK, Good);
        var budget = new Notes();
        var result = await Gateway(server).AskAsync(_request, budget, Cancel);

        Assert.Equal(("{\"ok\":true}", "Test Company", 0.00019m), (result.Answer!.Text, result.Answer.Provider, result.Answer.CostUsd));
        Assert.Equal("https://openrouter.ai/api/v1/chat/completions", server.Address);
        Assert.Equal("Bearer " + Key, server.Authorization);
        using var sent = JsonDocument.Parse(server.Body!);
        var provider = sent.RootElement.GetProperty("provider");
        Assert.True(provider.GetProperty("zdr").GetBoolean()); // only companies that keep nothing
        Assert.Equal("deny", provider.GetProperty("data_collection").GetString());
        Assert.True(provider.GetProperty("require_parameters").GetBoolean());
        Assert.Equal((0.2m, 0.8m), (provider.GetProperty("max_price").GetProperty("prompt").GetDecimal(), provider.GetProperty("max_price").GetProperty("completion").GetDecimal()));
        Assert.Equal("test/cheap", sent.RootElement.GetProperty("model").GetString());
        Assert.Equal(500, sent.RootElement.GetProperty("max_tokens").GetInt32());
        Assert.False(sent.RootElement.TryGetProperty("tools", out _)); // the model has nothing it could use
        Assert.DoesNotContain(Key, server.Body, StringComparison.Ordinal);
        Assert.True(budget.Most >= 0.00019m); // more was reserved than it cost
        Assert.Equal("Used", budget.Outcome);
    }

    [Fact]
    public async Task Nothing_is_sent_when_it_is_off_has_no_key_or_no_money()
    {
        var server = new PretendServer(HttpStatusCode.OK, Good);
        Assert.Equal(ModelProblem.Off, (await Gateway(server, mode: "Off").AskAsync(_request, new Notes(), Cancel)).Problem);
        Assert.Equal(ModelProblem.Limit, (await Gateway(server).AskAsync(_request, new Notes { Refuse = true }, Cancel)).Problem);
        foreach (var key in new[] { "", "short", "has a space in the middle of it" })
        {
            await File.WriteAllTextAsync(_keyFile, key, Cancel);
            Assert.Equal(ModelProblem.Off, (await Gateway(server).AskAsync(_request, new Notes(), Cancel)).Problem);
        }

        File.Delete(_keyFile);
        Assert.Equal(ModelProblem.Off, (await Gateway(server).AskAsync(_request, new Notes(), Cancel)).Problem);
        Assert.Null(server.Address);
    }

    [Theory]
    [InlineData("test/cheap-1", "test/expensive")] // another model answered
    [InlineData("\"finish_reason\":\"stop\"", "\"finish_reason\":\"length\"")]
    [InlineData("\"finish_reason\":\"stop\"", "\"finish_reason\":\"error\"")]
    [InlineData("\"content\":\"{\\\"ok\\\":true}\"", "\"content\":null")]
    [InlineData("\"choices\":[", "\"choices\":[],\"x\":[")]
    [InlineData("{\"model\"", "<html>{\"model\"")]
    public async Task Wrong_answer_is_not_used_and_still_counts_as_spent(string part, string changed)
    {
        Assert.Contains(part, Good, StringComparison.Ordinal);
        var budget = new Notes();
        var result = await Gateway(new PretendServer(HttpStatusCode.OK, Good.Replace(part, changed, StringComparison.Ordinal))).AskAsync(_request, budget, Cancel);
        Assert.Equal(ModelProblem.Failed, result.Problem);
        Assert.Equal(("Failed", null), (budget.Outcome, budget.Answer)); // no known cost, so the database keeps the whole reservation
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.PaymentRequired)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Redirect)]
    public async Task Refusal_from_the_service_is_a_normal_failure(HttpStatusCode status) =>
        Assert.Equal(ModelProblem.Failed, (await Gateway(new PretendServer(status, "{}")).AskAsync(_request, new Notes(), Cancel)).Problem);

    [Fact]
    public async Task Missing_cost_is_counted_at_our_highest_price()
    {
        var result = await Gateway(new PretendServer(HttpStatusCode.OK, Good.Replace(",\"cost\":0.00019", "", StringComparison.Ordinal))).AskAsync(_request, new Notes(), Cancel);
        Assert.Equal(((900 * 0.2m) + (200 * 0.8m)) / 1_000_000m, result.Answer!.CostUsd);
    }

    [Theory]
    [InlineData("On", 0.1, 0.1, true)]
    [InlineData("Live", 0.1, 0.1, false)] // live without a key file
    [InlineData("Off", 20, 0.1, true)] // a price that is far too high
    [InlineData("Off", 0, 0.1, true)]
    public void Wrong_settings_stop_the_program(string mode, double input, double output, bool withFile)
    {
        var options = Options(mode);
        options.KeyFile = withFile ? _keyFile : null;
        options.Routes["Hard"] = new RouteOptions { Model = "test/strong", MostInputPrice = (decimal)input, MostOutputPrice = (decimal)output };
        Assert.True(new AssistantOptionsValidator().Validate(null, options).Failed);
    }

    private OpenRouterGateway Gateway(PretendServer server, string mode = "Live") =>
        new(new HttpClient(server), Microsoft.Extensions.Options.Options.Create(Options(mode)), NullLogger<OpenRouterGateway>.Instance);

    private AssistantOptions Options(string mode) => new()
    {
        Mode = mode, KeyFile = _keyFile,
        Routes = Enum.GetNames<ModelRoute>().ToDictionary(r => r, _ => new RouteOptions { Model = "test/cheap", MostInputPrice = 0.2m, MostOutputPrice = 0.8m }),
    };

    public void Dispose() => File.Delete(_keyFile);

    private sealed class Notes : IModelBudget
    {
        public bool Refuse { get; init; }
        public decimal Most { get; private set; }
        public string? Outcome { get; private set; }
        public ModelAnswer? Answer { get; private set; }

        public Task<Guid?> ReserveAsync(ModelRoute route, string model, decimal mostUsd, CancellationToken cancellationToken)
        {
            Most = mostUsd;
            return Task.FromResult<Guid?>(Refuse ? null : Guid.NewGuid());
        }

        public Task SettleAsync(Guid callId, string outcome, ModelAnswer? answer, int milliseconds, CancellationToken cancellationToken)
        {
            (Outcome, Answer) = (outcome, answer);
            return Task.CompletedTask;
        }
    }

    private sealed class PretendServer(HttpStatusCode status, string answer) : HttpMessageHandler
    {
        public string? Address { get; private set; }
        public string? Authorization { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            (Address, Authorization) = (request.RequestUri!.ToString(), request.Headers.Authorization?.ToString());
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
        }
    }
}
