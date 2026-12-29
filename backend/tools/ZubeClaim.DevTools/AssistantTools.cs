using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ZubeClaim.Application.Assistants;
using ZubeClaim.Domain.Assistants;
using ZubeClaim.Infrastructure.Assistants;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.DevTools;

/// <summary>For the owner: money limits, a look at what would be sent, and measuring summaries on made-up claims.</summary>
internal static class AssistantTools
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private sealed record Usage(long Calls, decimal UsdToday, decimal UsdTotal, int CallsPerDay, decimal UsdPerDay, decimal UsdInTotal);
    private sealed record Result(SummaryDraft Draft, IReadOnlyList<SummarySentence> BuiltIn, int Calls, string? FirstProblem);

    public static async Task ShowLimitsAsync(ZubeClaimDbContext database)
    {
        var u = await database.Database.SqlQuery<Usage>($"""
            SELECT (SELECT count(*) FROM app.model_calls WHERE at > now() - interval '1 day') AS "Calls",
              (SELECT COALESCE(sum(COALESCE(cost_usd, reserved_usd)), 0) FROM app.model_calls WHERE at > now() - interval '1 day') AS "UsdToday",
              (SELECT COALESCE(sum(COALESCE(cost_usd, reserved_usd)), 0) FROM app.model_calls) AS "UsdTotal",
              calls_per_day AS "CallsPerDay", usd_per_day AS "UsdPerDay", usd_in_total AS "UsdInTotal" FROM app.model_limits
            """).SingleAsync();
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"Last 24 hours: {u.Calls} of {u.CallsPerDay} calls, ${u.UsdToday:0.00000} of ${u.UsdPerDay:0.00###}. In total: ${u.UsdTotal:0.00000} of ${u.UsdInTotal:0.00###}."));
    }

    public static async Task<bool> SetLimitsAsync(ZubeClaimDbContext database, string calls, string perDay, string inTotal)
    {
        if (!int.TryParse(calls, NumberStyles.None, CultureInfo.InvariantCulture, out var c)
            || !decimal.TryParse(perDay, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var d)
            || !decimal.TryParse(inTotal, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var t) || c > 1000 || d > 1 || t > 5)
        {
            Console.Error.WriteLine("Refused. At most 1000 calls and 1 dollar a day, and 5 dollars in total.");
            return false;
        }

        await database.Database.ExecuteSqlAsync($"UPDATE app.model_limits SET calls_per_day = {c}, usd_per_day = {d}, usd_in_total = {t}");
        await ShowLimitsAsync(database);
        return true;
    }

    /// <summary>Prints the complete requests, without a key and without sending anything.</summary>
    public static void ShowRequests(AssistantOptions options)
    {
        var examples = SummaryExamples.Make(60).Select(e => FactAssistants.Number(SummaryExamples.Look(e))).ToList();
        foreach (var route in new[] { ModelRoute.Normal, ModelRoute.Hard })
        {
            Print(SummaryPrompt.Ask(examples.First(f => SummaryPrompt.Choose(f) == route), route));
        }

        Print(QuestionService.Describe("Could Mr Okafor tell us whether many claims got turned away?"));

        void Print(ModelRequest request)
        {
            Console.WriteLine($"--- {request.Route}");
            Console.WriteLine(OpenRouterGateway.Describe(request, options.Routes[request.Route.ToString()]).ToJsonString(Json));
        }
    }

    /// <summary>Writes summaries of made-up claims and counts what the check found. Live only when the caller says so.</summary>
    public static async Task MeasureAsync(ZubeClaimDbContext database, AssistantOptions options, int count, string output, int skip = 0)
    {
        using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false });
        var gateway = new Recorder(new OpenRouterGateway(http, Options.Create(options), NullLogger<OpenRouterGateway>.Instance));
        List<Result> results = [];
        List<object> texts = [];
        foreach (var example in SummaryExamples.Make(60).Skip(skip).Take(count))
        {
            gateway.Answers.Clear();
            var store = new JobCheckpointStore("measure", null, null, (_, _) => Task.CompletedTask);
            var draft = await SummaryWorkflow.RunAsync(SummaryWorkflow.Build(gateway, new OwnerBudget(database), _ => { }), example, store, "measure", CancellationToken.None);
            var first = FirstProblem(gateway.Answers, draft.Facts);
            results.Add(new Result(draft, SummaryCheck.BuiltIn(draft.Facts), gateway.Answers.Count, first));
            texts.Add(new
            {
                facts = draft.Facts.Select(f => $"{f.Id}{(f.Important ? "*" : "")}: {f.Text}"),
                route = SummaryPrompt.Choose(draft.Facts).ToString(),
                draft.Model,
                draft.Provider,
                draft.WhyBuiltIn,
                firstAnswer = first ?? "Accepted",
                summary = draft.Sentences.Select(s => $"{(s.AddedByRules ? "(added) " : "")}{s.Text} [{string.Join(",", s.Facts)}]"),
                rejected = draft.WhyBuiltIn is null ? null : gateway.Answers.ToArray(),
            });
        }

        var written = results.Where(r => r.Draft.Model is not null).ToList();
        var times = written.Select(r => r.Draft.Milliseconds).Order().ToList();
        var usd = results.Sum(r => r.Draft.CostUsd);
        var report = new
        {
            warning = "Made-up claims only. The checks prove sources and numbers, not good writing; a person must read the texts.",
            prompt = SummaryPrompt.Version,
            live = options.IsLive,
            claims = results.Count,
            routes = options.Routes.ToDictionary(r => r.Key, r => r.Value.Model),
            writtenByModel = written.Count,
            acceptedAtFirstTry = results.Count(r => r.FirstProblem is null),
            firstAnswerProblems = results.Where(r => r.FirstProblem is not null).GroupBy(r => r.FirstProblem!).ToDictionary(g => g.Key, g => g.Count()),
            byRoute = written.GroupBy(r => r.Draft.Route!).ToDictionary(g => g.Key, g => g.Count()),
            providers = written.GroupBy(r => r.Draft.Provider!).ToDictionary(g => g.Key, g => g.Count()),
            importantFactsMentionedByModel = Share(written.Sum(r => Said(r.Draft)), written.Sum(r => r.Draft.Facts.Count(f => f.Important))),
            wordsPerSummary = new { model = Words(written.Select(r => r.Draft.Sentences)), builtIn = Words(results.Select(r => r.BuiltIn)) },
            milliseconds = times.Count == 0 ? null : new { middle = times[times.Count / 2], slowest20th = times[(int)(times.Count * 0.95)] },
            calls = results.Sum(r => r.Calls),
            usd,
            usdPerSummary = written.Count == 0 ? 0 : Math.Round(usd / written.Count, 6),
        };
        await File.WriteAllTextAsync(output, JsonSerializer.Serialize(new { report, texts }, Json) + "\n");
        Console.WriteLine(JsonSerializer.Serialize(report, Json));
        await ShowLimitsAsync(database);
    }

    public static AssistantOptions ReadOptions(string settingsFile, string? keyFile)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(settingsFile));
        var options = file.RootElement.GetProperty("Assistants").Deserialize<AssistantOptions>()!;
        (options.Mode, options.KeyFile) = (keyFile is null ? "Off" : "Live", keyFile);
        var valid = new AssistantOptionsValidator().Validate(null, options);
        return valid.Succeeded ? options : throw new InvalidOperationException(valid.FailureMessage);
    }

    private static string? FirstProblem(List<string?> answers, IReadOnlyList<Fact> facts)
    {
        if (answers.Count == 0)
        {
            return "NotAsked";
        }

        return answers[0] is not { } text ? "Failed" : SummaryPrompt.Read(text) is not { } sentences ? "WrongForm" : SummaryCheck.FindProblem(sentences, facts);
    }

    private static int Said(SummaryDraft draft) => draft.Facts.Count(f => f.Important && draft.Sentences.Any(s => !s.AddedByRules && s.Facts.Contains(f.Id)));
    private static double Share(int part, int whole) => whole == 0 ? 0 : Math.Round((double)part / whole, 3);
    private static int Words(IEnumerable<IReadOnlyList<SummarySentence>> all) => (int)all.Select(s => s.Sum(x => x.Text.Split(' ').Length)).DefaultIfEmpty().Average();

    private sealed class Recorder(IModelGateway inner) : IModelGateway
    {
        public List<string?> Answers { get; } = [];
        public bool IsLive => inner.IsLive;

        public async Task<ModelResult> AskAsync(ModelRequest request, IModelBudget budget, CancellationToken cancellationToken)
        {
            var result = await inner.AskAsync(request, budget, cancellationToken);
            if (result.Problem is null or ModelProblem.Failed)
            {
                Answers.Add(result.Answer?.Text);
            }

            return result;
        }
    }

    /// <summary>The same limits and the same cost book as the running program.</summary>
    private sealed class OwnerBudget(ZubeClaimDbContext database) : IModelBudget
    {
        public Task<Guid?> ReserveAsync(ModelRoute route, string model, decimal mostUsd, CancellationToken cancellationToken) =>
            database.Database.SqlQuery<Guid?>($"SELECT app.reserve_call(NULL, {route.ToString()}, {model}, {mostUsd}) AS \"Value\"").SingleAsync(cancellationToken);

        public Task SettleAsync(Guid callId, string outcome, ModelAnswer? answer, int milliseconds, CancellationToken cancellationToken) =>
            database.Database.ExecuteSqlAsync($"SELECT app.settle_call({callId}, {outcome}, {answer?.Provider}::varchar, {answer?.InputTokens}::int, {answer?.OutputTokens}::int, {answer?.CostUsd}::numeric, {milliseconds})", cancellationToken);
    }
}
