using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ZubeClaim.Application.Assistants;

namespace ZubeClaim.Infrastructure.Assistants;

/// <summary>One model for one difficulty. Prices are in US dollars per million tokens and are the most we accept.</summary>
public sealed class RouteOptions
{
    public string Model { get; set; } = string.Empty;
    public decimal MostInputPrice { get; set; }
    public decimal MostOutputPrice { get; set; }
}

public sealed class AssistantOptions
{
    /// <summary>"Off" or "Live". Off unless somebody deliberately changes it.</summary>
    public string Mode { get; set; } = "Off";

    /// <summary>A private file outside the project. The key is never a setting, so it cannot end up in a settings file.</summary>
    public string? KeyFile { get; set; }
    public Dictionary<string, RouteOptions> Routes { get; set; } = [];
    public bool IsLive => Mode == "Live";
}

public sealed class AssistantOptionsValidator : IValidateOptions<AssistantOptions>
{
    /// <summary>A typing mistake in a price must not become expensive.</summary>
    private const decimal HighestAcceptedPrice = 5m;

    public ValidateOptionsResult Validate(string? name, AssistantOptions options)
    {
        if (options.Mode is not ("Off" or "Live"))
        {
            return ValidateOptionsResult.Fail("Setting 'Assistants:Mode' must be Off or Live.");
        }

        foreach (var route in Enum.GetNames<ModelRoute>())
        {
            if (!options.Routes.TryGetValue(route, out var chosen) || chosen.Model.Length is < 3 or > 100 || chosen.MostInputPrice is <= 0 or > HighestAcceptedPrice
                || chosen.MostOutputPrice is <= 0 or > HighestAcceptedPrice)
            {
                return ValidateOptionsResult.Fail($"Setting 'Assistants:Routes:{route}' needs a model and prices of at most {HighestAcceptedPrice.ToString(CultureInfo.InvariantCulture)} dollars.");
            }
        }

        return options.IsLive && (string.IsNullOrWhiteSpace(options.KeyFile) || !Path.IsPathFullyQualified(options.KeyFile))
            ? ValidateOptionsResult.Fail("Setting 'Assistants:KeyFile' must be the full path of the private key file.")
            : ValidateOptionsResult.Success;
    }
}

/// <summary>
/// The only code that talks to a language model outside. It refuses to send anything unless live use is on, a key exists and
/// the database reserved the money. It accepts only companies that keep no data, never above our highest price.
/// </summary>
public sealed partial class OpenRouterGateway(HttpClient http, IOptions<AssistantOptions> options, ILogger<OpenRouterGateway> logger) : IModelGateway
{
    public static readonly Uri Address = new("https://openrouter.ai/api/v1/chat/completions");
    private static readonly TimeSpan LongestCall = TimeSpan.FromSeconds(25);
    private const int LongestAnswer = 8_000;

    public bool IsLive => options.Value.IsLive;

    public async Task<ModelResult> AskAsync(ModelRequest request, IModelBudget budget, CancellationToken cancellationToken)
    {
        if (!IsLive || await ReadKeyAsync(cancellationToken) is not { } key)
        {
            return new ModelResult(null, ModelProblem.Off);
        }

        var route = options.Value.Routes[request.Route.ToString()];
        // Never fewer tokens than characters divided by two: this guess must be too high, not too low.
        var inputTokens = ((request.Instructions.Length + request.Content.Length + request.Schema.Length) / 2) + 200;
        var most = ((inputTokens * route.MostInputPrice) + (request.MostOutputTokens * route.MostOutputPrice)) / 1_000_000m;
        if (await budget.ReserveAsync(request.Route, route.Model, most, cancellationToken) is not { } reservation)
        {
            return new ModelResult(null, ModelProblem.Limit);
        }

        var watch = Stopwatch.StartNew();
        var answer = await SendAsync(request, route, key, cancellationToken);
        await budget.SettleAsync(reservation, answer is null ? "Failed" : "Used", answer, (int)watch.ElapsedMilliseconds, CancellationToken.None);
        return answer is null ? new ModelResult(null, ModelProblem.Failed) : new ModelResult(answer, null);
    }

    /// <summary>The exact text that would be sent, so the owner can read it first.</summary>
    public static JsonObject Describe(ModelRequest request, RouteOptions route) => new()
    {
        ["model"] = route.Model,
        ["messages"] = new JsonArray(
            new JsonObject { ["role"] = "system", ["content"] = request.Instructions },
            new JsonObject { ["role"] = "user", ["content"] = request.Content }),
        ["max_tokens"] = request.MostOutputTokens,
        ["reasoning"] = new JsonObject { ["effort"] = request.Route is ModelRoute.Hard ? "low" : "minimal", ["exclude"] = true },
        ["response_format"] = new JsonObject
        {
            ["type"] = "json_schema",
            ["json_schema"] = new JsonObject { ["name"] = request.SchemaName, ["strict"] = true, ["schema"] = JsonNode.Parse(request.Schema) },
        },
        ["provider"] = new JsonObject
        {
            ["zdr"] = true,
            ["data_collection"] = "deny",
            ["require_parameters"] = true,
            ["max_price"] = new JsonObject { ["prompt"] = route.MostInputPrice, ["completion"] = route.MostOutputPrice },
        },
        ["usage"] = new JsonObject { ["include"] = true },
    };

    private async Task<ModelAnswer?> SendAsync(ModelRequest request, RouteOptions route, string key, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(LongestCall);
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, Address) { Content = JsonContent.Create(Describe(request, route)) };
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            using var response = await http.SendAsync(message, limit.Token);
            if (response.StatusCode is not HttpStatusCode.OK)
            {
                LogProblem(logger, ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture)); // the body could repeat our text
                return null;
            }

            using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(limit.Token), cancellationToken: limit.Token);
            return Read(body.RootElement, route);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or InvalidOperationException or KeyNotFoundException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogProblem(logger, ex.GetType().Name);
            return null;
        }
    }

    private ModelAnswer? Read(JsonElement body, RouteOptions route)
    {
        var model = body.TryGetProperty("model", out var m) ? m.GetString() : null;
        if (model is null || !model.StartsWith(route.Model, StringComparison.OrdinalIgnoreCase))
        {
            LogProblem(logger, "OtherModel");
            return null;
        }

        var choices = body.GetProperty("choices");
        if (choices.GetArrayLength() == 0)
        {
            LogProblem(logger, "Empty");
            return null;
        }

        var choice = choices[0];
        var text = choice.GetProperty("message").GetProperty("content").GetString();
        if (choice.GetProperty("finish_reason").GetString() != "stop" || text is not { Length: > 0 and <= LongestAnswer })
        {
            LogProblem(logger, "Incomplete");
            return null;
        }

        var usage = body.GetProperty("usage");
        var (input, output) = (usage.GetProperty("prompt_tokens").GetInt32(), usage.GetProperty("completion_tokens").GetInt32());
        // If the service does not say what it cost, we assume our highest price.
        var cost = usage.TryGetProperty("cost", out var c) && c.TryGetDecimal(out var told) && told >= 0
            ? told
            : ((input * route.MostInputPrice) + (output * route.MostOutputPrice)) / 1_000_000m;
        var provider = body.TryGetProperty("provider", out var p) ? p.GetString() : null;
        return new ModelAnswer(text, Short(model), Short(provider ?? "not named"), input, output, cost);
    }

    private static string Short(string text) => new([.. text.Where(c => !char.IsControl(c)).Take(100)]);

    private async Task<string?> ReadKeyAsync(CancellationToken cancellationToken)
    {
        try
        {
            var key = (await File.ReadAllTextAsync(options.Value.KeyFile!, cancellationToken)).Trim();
            return key.Length is >= 20 and <= 200 && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? key : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogProblem(logger, "NoKey");
            return null;
        }
    }

    [LoggerMessage(EventId = 2401, Level = LogLevel.Warning, Message = "The language model gave no usable answer: {Reason}")]
    private static partial void LogProblem(ILogger logger, string reason);
}
