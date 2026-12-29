using ZubeClaim.Application.Assistants;

namespace ZubeClaim.Tests.Support;

/// <summary>Stands in for the language model. No test ever reaches a real one.</summary>
public sealed class StubModel : IModelGateway
{
    /// <summary>Gives the text of each answer in turn. Null means the service failed.</summary>
    public Func<ModelRequest, string?>? Reply { get; set; }
    public List<ModelRequest> Seen { get; } = [];
    public decimal Price { get; set; } = 0.0004m;
    public bool IsLive => Reply is not null;

    public async Task<ModelResult> AskAsync(ModelRequest request, IModelBudget budget, CancellationToken cancellationToken)
    {
        if (Reply is null)
        {
            return new ModelResult(null, ModelProblem.Off);
        }

        if (await budget.ReserveAsync(request.Route, "test/model", Price, cancellationToken) is not { } call)
        {
            return new ModelResult(null, ModelProblem.Limit);
        }

        Seen.Add(request);
        var answer = Reply(request) is { } text ? new ModelAnswer(text, "test/model", "Test", 100, 50, Price) : null;
        await budget.SettleAsync(call, answer is null ? "Failed" : "Used", answer, 5, cancellationToken);
        return answer is null ? new ModelResult(null, ModelProblem.Failed) : new ModelResult(answer, null);
    }
}
