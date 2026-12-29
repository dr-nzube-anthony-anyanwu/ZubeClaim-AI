using System.Diagnostics;
using System.Text.Json;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Workflows.Checkpointing;
using ZubeClaim.Application.Assistants;
using ZubeClaim.Domain.Assistants;

namespace ZubeClaim.Infrastructure.Assistants;

/// <summary>A fact before it has its number.</summary>
public sealed record Finding(FactKind Kind, string Text, bool Important);

/// <summary>What travels from one assistant to the next. It is saved after every step.</summary>
public sealed record SummaryWork(SummaryCase Case, IReadOnlyList<Finding> Found, SummaryDraft? Draft = null);

public sealed record SummaryDraft(IReadOnlyList<Fact> Facts, IReadOnlyList<SummarySentence> Sentences, string? Route, string? Model, string? Provider,
    string? WhyBuiltIn, decimal CostUsd, int Milliseconds);

/// <summary>
/// The assistants in their fixed order (ADR-029). Six state facts with exact code; only the last may ask a language model, and its
/// answer must pass SummaryCheck. There is no step that can change a claim, and no assistant can choose the next step.
/// </summary>
public static class SummaryWorkflow
{
    public const int MostCalls = 3;

    public static Workflow Build(IModelGateway gateway, IModelBudget budget, Action<SummaryDraft> written)
    {
        var order = new[]
        {
            Step("orchestrator", FactAssistants.Claim),
            Step("eligibility", FactAssistants.Eligibility),
            Step("validation", FactAssistants.Validation),
            Step("documentation", FactAssistants.Documentation),
            Step("documents", FactAssistants.Documents),
            Step("risk", FactAssistants.Risk),
            Bind("writer", async (work, cancellationToken) =>
            {
                var finished = await WriteAsync(work, gateway, budget, cancellationToken);
                written(finished.Draft!);
                return finished;
            }),
        };
        var builder = new WorkflowBuilder(order[0]);
        for (var i = 1; i < order.Length; i++)
        {
            builder.AddEdge(order[i - 1], order[i]);
        }

        return builder.WithOutputFrom(order[^1]).Build();
    }

    /// <summary>Runs from the start, or from the saved step after a crash.</summary>
    public static async Task<SummaryDraft> RunAsync(Workflow workflow, SummaryCase start, JsonCheckpointStore store, string session, CancellationToken cancellationToken)
    {
        var manager = CheckpointManager.CreateJson(store);
        var saved = await manager.GetLatestCheckpointAsync(session, cancellationToken);
        await using var run = saved is null
            ? await InProcessExecution.RunStreamingAsync(workflow, new SummaryWork(start, []), manager, session, cancellationToken)
            : await InProcessExecution.ResumeStreamingAsync(workflow, saved, manager, cancellationToken);
        SummaryDraft? draft = null;
        await foreach (var step in run.WatchStreamAsync(cancellationToken))
        {
            draft = step switch
            {
                WorkflowErrorEvent or ExecutorFailedEvent => throw new InvalidOperationException("A step of the summary failed."),
                WorkflowOutputEvent { Data: SummaryWork { Draft: { } done } } => done,
                _ => draft,
            };
        }

        return draft ?? throw new InvalidOperationException("The summary did not finish.");
    }

    private static ExecutorBinding Step(string name, Func<SummaryCase, IEnumerable<(FactKind Kind, string Text, bool Important)>> look) => Bind(name, (work, _) =>
        ValueTask.FromResult(work with { Found = [.. work.Found, .. look(work.Case).Select(f => new Finding(f.Kind, f.Text, f.Important))] }));

    private static ExecutorBinding Bind(string name, Func<SummaryWork, CancellationToken, ValueTask<SummaryWork>> work) => work.BindAsExecutor(name, null, false);

    private static async ValueTask<SummaryWork> WriteAsync(SummaryWork work, IModelGateway gateway, IModelBudget budget, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        var facts = FactAssistants.Number(work.Found.Select(f => (f.Kind, f.Text, f.Important)));
        var route = SummaryPrompt.Choose(facts);
        var (cost, problem) = (0m, (string?)null);
        for (var attempt = 0; attempt < MostCalls; attempt++)
        {
            var result = await gateway.AskAsync(SummaryPrompt.Ask(facts, route, problem), budget, cancellationToken);
            cost += result.Answer?.CostUsd ?? 0;
            if (result.Problem is { } reason)
            {
                problem ??= reason.ToString();
                if (reason is not ModelProblem.Failed)
                {
                    break; // switched off or out of budget: asking again changes nothing
                }

                continue;
            }

            var sentences = SummaryPrompt.Read(result.Answer!.Text);
            problem = sentences is null ? "WrongForm" : SummaryCheck.FindProblem(sentences, facts);
            if (problem is null)
            {
                return Done(SummaryCheck.Complete(sentences!, facts), result.Answer, null);
            }
        }

        return Done(SummaryCheck.BuiltIn(facts), null, problem ?? "Failed");

        SummaryWork Done(IReadOnlyList<SummarySentence> sentences, ModelAnswer? answer, string? why) => work with
        {
            Draft = new SummaryDraft(facts, sentences, answer is null ? null : route.ToString(), answer?.Model, answer?.Provider, why, cost, (int)watch.ElapsedMilliseconds),
        };
    }
}

/// <summary>Keeps only the newest step of one job, in our own database.</summary>
public sealed class JobCheckpointStore(string session, CheckpointInfo? latest, JsonElement? saved, Func<string, JsonElement, Task> save) : JsonCheckpointStore
{
    private CheckpointInfo? _latest = latest;
    private JsonElement? _saved = saved;

    public override async ValueTask<CheckpointInfo> CreateCheckpointAsync(string sessionId, JsonElement value, CheckpointInfo? parent = null)
    {
        var info = new CheckpointInfo(session, Guid.NewGuid().ToString("N"));
        await save(info.CheckpointId, value);
        (_latest, _saved) = (info, value.Clone());
        return info;
    }

    public override ValueTask<JsonElement> RetrieveCheckpointAsync(string sessionId, CheckpointInfo key) =>
        _saved is { } value && key.CheckpointId == _latest?.CheckpointId ? ValueTask.FromResult(value) : throw new KeyNotFoundException("This step was not saved.");

    public override ValueTask<IEnumerable<CheckpointInfo>> RetrieveIndexAsync(string sessionId, CheckpointInfo? withParent = null) =>
        ValueTask.FromResult<IEnumerable<CheckpointInfo>>(_latest is null || withParent is not null ? [] : [_latest]);
}
