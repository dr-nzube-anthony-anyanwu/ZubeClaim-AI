using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Assistants;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Assistants;

namespace ZubeClaim.Api.Endpoints;

public sealed record AskRequest([property: Required, StringLength(200, MinimumLength = 3)] string Text);
public sealed record MeasureRequest(Metric Metric, Period Period);
public sealed record SummaryResponse(IReadOnlyList<SummarySentence> Sentences, IReadOnlyList<Fact> Facts, string? Model, string? Provider, string? WhyBuiltIn,
    string CostUsd, int Milliseconds, DateTimeOffset At, bool IsCurrent);
public sealed record SummaryStatusResponse(SummaryState? State, SummaryResponse? Summary, bool ModelIsLive);
public sealed record AnswerResponse(bool Understood, Metric? Metric, Period? Period, DateOnly? From, DateOnly? To, string? Value, bool UnderstoodByModel);

/// <summary>The assistants' addresses. They describe and count; none of them can change a claim.</summary>
public sealed class AssistantEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/claims/{id:guid}/summary", async Task<Results<Ok<SummaryStatusResponse>, NotFound>> (Guid id, IActorAccessor actors, ISummaryService service, CancellationToken cancel) =>
            await service.GetAsync(actors.Current!, id, cancel) is not { } found ? TypedResults.NotFound() : TypedResults.Ok(new SummaryStatusResponse(found.State,
                found.Summary is not { } s ? null : new SummaryResponse(s.Sentences, s.Facts, s.Model, s.Provider, s.WhyBuiltIn, s.CostUsd.ToString("0.00000", CultureInfo.InvariantCulture),
                    s.Milliseconds, s.At, s.IsCurrent), found.ModelIsLive)))
            .RequireAuthorization(Policies.HintReaders);
        endpoints.MapPost("/api/v1/claims/{id:guid}/summary", async Task<Results<Accepted, NotFound>> (Guid id, IActorAccessor actors, ISummaryService service, CancellationToken cancel) =>
            await service.RequestAsync(actors.Current!, id, cancel) ? TypedResults.Accepted((string?)null) : TypedResults.NotFound())
            .RequireAuthorization(Policies.ClaimsReviewer).RequireRateLimiting(RateLimits.Uploads);

        var questions = endpoints.MapGroup("/api/v1/questions").RequireAuthorization(Policies.QuestionAskers).RequireRateLimiting(RateLimits.Uploads);
        questions.MapPost("/", async (AskRequest request, IActorAccessor actors, IQuestionService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.AskAsync(actors.Current!, request.Text, cancel) is { } answer
                ? Describe(answer) : new AnswerResponse(false, null, null, null, null, null, false)));
        questions.MapPost("/measure", async (MeasureRequest request, IActorAccessor actors, IQuestionService service, CancellationToken cancel) =>
            TypedResults.Ok(Describe(await service.MeasureAsync(actors.Current!, new SafeQuestion(request.Metric, request.Period), cancel))));
    }

    private static AnswerResponse Describe(QuestionAnswer a) => new(true, a.Metric, a.Period, a.From, a.To,
        a.Value?.ToString(a.Metric is Metric.AmountClaimed or Metric.AmountPaid ? "0.00" : a.Metric is Metric.DaysToDecision ? "0.0" : "0", CultureInfo.InvariantCulture), a.UnderstoodByModel);
}
