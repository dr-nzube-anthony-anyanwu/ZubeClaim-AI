using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Assistants;

namespace ZubeClaim.Application.Assistants;

/// <summary>How difficult the work is. Each difficulty has its own model and its own highest price.</summary>
public enum ModelRoute
{
    /// <summary>Understanding a short question.</summary>
    Light,
    Normal,

    /// <summary>Many services, documents or contradictions.</summary>
    Hard,
}

public sealed record ModelRequest(ModelRoute Route, string Instructions, string Content, string SchemaName, string Schema, int MostOutputTokens);
public sealed record ModelAnswer(string Text, string Model, string Provider, int InputTokens, int OutputTokens, decimal CostUsd);

public enum ModelProblem
{
    /// <summary>Live use is not switched on, or there is no key. Nothing was sent.</summary>
    Off,

    /// <summary>A limit on calls or money was reached. Nothing was sent.</summary>
    Limit,

    /// <summary>The service was slow, busy or answered in a wrong form.</summary>
    Failed,
}

public sealed record ModelResult(ModelAnswer? Answer, ModelProblem? Problem);

/// <summary>Who pays the call and where its cost is written down. Every call is reserved in the database first.</summary>
public interface IModelBudget
{
    Task<Guid?> ReserveAsync(ModelRoute route, string model, decimal mostUsd, CancellationToken cancellationToken);
    Task SettleAsync(Guid callId, string outcome, ModelAnswer? answer, int milliseconds, CancellationToken cancellationToken);
}

/// <summary>The only door to a language model outside this computer.</summary>
public interface IModelGateway
{
    bool IsLive { get; }
    Task<ModelResult> AskAsync(ModelRequest request, IModelBudget budget, CancellationToken cancellationToken);
}

public enum SummaryState
{
    Waiting,
    Running,
    Done,
    Failed,
}

public sealed record SummaryView(IReadOnlyList<SummarySentence> Sentences, IReadOnlyList<Fact> Facts, string? Model, string? Provider, string? WhyBuiltIn,
    decimal CostUsd, int Milliseconds, DateTimeOffset At, bool IsCurrent);

/// <summary>State belongs to the newest request; Summary is the newest finished one.</summary>
public sealed record SummaryStatus(SummaryState? State, SummaryView? Summary, bool ModelIsLive);

public interface ISummaryService
{
    Task<SummaryStatus?> GetAsync(Actor actor, Guid claimId, CancellationToken cancellationToken);
    Task<bool> RequestAsync(Actor actor, Guid claimId, CancellationToken cancellationToken);
}

/// <summary>Value is a count, an amount or a number of days, depending on the metric. Null means there is nothing to measure.</summary>
public sealed record QuestionAnswer(Metric Metric, Period Period, DateOnly? From, DateOnly? To, decimal? Value, bool UnderstoodByModel);

public interface IQuestionService
{
    /// <summary>Null means the question was not understood. The person then picks from the list.</summary>
    Task<QuestionAnswer?> AskAsync(Actor actor, string text, CancellationToken cancellationToken);
    Task<QuestionAnswer> MeasureAsync(Actor actor, SafeQuestion question, CancellationToken cancellationToken);
}
