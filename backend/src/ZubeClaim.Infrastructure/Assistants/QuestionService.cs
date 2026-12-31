using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using ZubeClaim.Application.Assistants;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Assistants;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Settlements;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Assistants;

/// <summary>
/// Answers questions about totals. A language model may only choose an entry from the list; the number always comes from
/// these fixed queries, which run with the person's own rights and only for their own organization.
/// </summary>
public sealed class QuestionService(ActorTransaction transactions, AuditTrail audit, IModelGateway gateway, NpgsqlDataSource source, TimeProvider clock) : IQuestionService
{
    private const string Instructions = """
        Choose which statistic a question about health insurance claims asks for. Words that were removed for privacy appear as "...".
        ClaimsReceived: number of claims received. ClaimsApproved: number approved, fully or partly. ClaimsRefused: number refused. ClaimsOpen: number waiting for a decision.
        AppealsReceived: number of appeals. AmountClaimed: money asked for. AmountPaid: money paid. DaysToDecision: how long decisions take. PaymentsWithoutAnswer: payments whose result is unknown.
        If the question asks for anything else, or for a period that is not on the list, answer None. When no period is given, answer AllTime.
        """;

    private static readonly string Schema = JsonSerializer.Serialize(new
    {
        type = "object", additionalProperties = false, required = new[] { "metric", "period" },
        properties = new
        {
            metric = new { type = "string", @enum = (string[])[.. Enum.GetNames<Metric>(), "None"] },
            period = new { type = "string", @enum = (string[])[.. Enum.GetNames<Period>(), "None"] },
        },
    });

    public async Task<QuestionAnswer?> AskAsync(Actor actor, string text, CancellationToken cancellationToken)
    {
        RequireAllowed(actor);
        if (QuestionReader.HoldsPrivateDetail(text))
        {
            throw new DomainRuleException("Please leave out member numbers, emails and other long numbers. Questions are only about totals.");
        }

        if (QuestionReader.Read(text) is { } understood)
        {
            return await MeasureAsync(actor, understood, cancellationToken);
        }

        var chosen = await ChooseAsync(actor, text, cancellationToken);
        return chosen is null ? null : await MeasureAsync(actor, chosen, cancellationToken) with { UnderstoodByModel = true };
    }

    /// <summary>What would be sent for a question. Only words from our own list survive.</summary>
    public static ModelRequest Describe(string text) => new(ModelRoute.Light, Instructions, "Question: " + QuestionReader.OnlyKnownWords(text), "statistic", Schema, 400);

    private async Task<SafeQuestion?> ChooseAsync(Actor actor, string text, CancellationToken cancellationToken)
    {
        var result = await gateway.AskAsync(Describe(text), new QuestionBudget(transactions, source, actor), cancellationToken);
        if (result.Answer is null)
        {
            return null;
        }

        try
        {
            using var answer = JsonDocument.Parse(result.Answer.Text);
            return Pick<Metric>("metric") is { } metric && Pick<Period>("period") is { } period ? new SafeQuestion(metric, period) : null;

            T? Pick<T>(string name) where T : struct, Enum =>
                answer.RootElement.GetProperty(name).GetString() is { } word && Enum.GetNames<T>().Contains(word) ? Enum.Parse<T>(word) : null;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    public Task<QuestionAnswer> MeasureAsync(Actor actor, SafeQuestion question, CancellationToken cancellationToken)
    {
        RequireAllowed(actor);
        var organization = actor.Organization!;
        var (from, to) = Days(question.Period);
        return transactions.RunAsync(actor.UserId, organization.Id, async database =>
        {
            var (start, end) = (Start(from ?? DateOnly.MinValue.AddYears(1899)), Start((to ?? BusinessCalendar.Today(clock.GetUtcNow())).AddDays(1)));
            var claims = organization.Type is OrganizationType.Insurer
                ? database.Claims.Where(c => c.InsurerId == organization.Id)
                : database.Claims.Where(c => c.ProviderId == organization.Id);
            var steps = from e in database.ClaimEvents
                        join c in claims on e.ClaimId equals c.Id
                        where e.At >= start && e.At < end
                        select e;
            // A claim that returns from a cancelled payment is not approved a second time.
            var decided = steps.Where(e => e.From == ClaimState.UnderReview || e.From == ClaimState.AwaitingSecondApproval);
            decimal? value = question.Metric switch
            {
                Metric.ClaimsReceived => await steps.CountAsync(e => e.To == ClaimState.Submitted, cancellationToken),
                Metric.ClaimsApproved => await decided.CountAsync(e => e.To == ClaimState.Approved || e.To == ClaimState.PartiallyApproved, cancellationToken),
                Metric.ClaimsRefused => await decided.CountAsync(e => e.To == ClaimState.Denied, cancellationToken),
                Metric.AppealsReceived => await steps.CountAsync(e => e.To == ClaimState.AppealPending, cancellationToken),
                Metric.ClaimsOpen => await claims.CountAsync(c => c.State == ClaimState.Submitted || c.State == ClaimState.UnderReview || c.State == ClaimState.NeedsInformation
                    || c.State == ClaimState.Resubmitted || c.State == ClaimState.AppealPending || c.State == ClaimState.AwaitingSecondApproval, cancellationToken),
                Metric.AmountClaimed => await (from r in database.ClaimRevisions
                                               join c in claims on r.ClaimId equals c.Id
                                               where r.Number == 1 && r.SubmittedAt >= start && r.SubmittedAt < end
                                               select r.Total).SumAsync(cancellationToken),
                Metric.AmountPaid => await Paid(database, organization, start, end).SumAsync(s => s.Kind == SettlementKind.Payment ? s.Amount : -s.Amount, cancellationToken),
                Metric.PaymentsWithoutAnswer => organization.Type is OrganizationType.Insurer
                    ? await database.Settlements.CountAsync(s => s.InsurerId == organization.Id && s.State == SettlementState.Sending, cancellationToken)
                    : null,
                _ => await DaysToDecisionAsync(database, claims, start, end, cancellationToken),
            };
            audit.Add("question.answered", actor.UserId, organization.Id, null);
            await database.SaveChangesAsync(cancellationToken);
            var isNow = question.Metric is Metric.ClaimsOpen or Metric.PaymentsWithoutAnswer; // these describe this moment, whatever period was asked
            return new QuestionAnswer(question.Metric, isNow ? Period.Today : question.Period, isNow ? null : from, isNow ? null : to, value, false);
        }, cancellationToken);
    }

    private static IQueryable<Domain.Settlements.Settlement> Paid(ZubeClaimDbContext database, ActiveOrganization organization, DateTimeOffset start, DateTimeOffset end) =>
        database.Settlements.Where(s => (organization.Type == OrganizationType.Insurer ? s.InsurerId == organization.Id : s.ProviderId == organization.Id)
            && s.State == SettlementState.Paid && s.CompletedAt >= start && s.CompletedAt < end);

    /// <summary>From the first submission to the first decision that the clinic saw, in days with one decimal.</summary>
    private static async Task<decimal?> DaysToDecisionAsync(ZubeClaimDbContext database, IQueryable<Claim> claims, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
    {
        ClaimState[] decisions = [ClaimState.Approved, ClaimState.PartiallyApproved, ClaimState.Denied];
        var spans = await (from c in claims
                           let sent = database.ClaimEvents.Where(e => e.ClaimId == c.Id && e.To == ClaimState.Submitted).Min(e => (DateTimeOffset?)e.At)
                           let done = database.ClaimEvents.Where(e => e.ClaimId == c.Id && decisions.Contains(e.To)).Min(e => (DateTimeOffset?)e.At)
                           where sent != null && done != null && done >= start && done < end
                           select new { sent, done }).Take(10_000).ToListAsync(cancellationToken);
        return spans.Count == 0 ? null : Math.Round((decimal)spans.Average(s => Math.Max((s.done!.Value - s.sent!.Value).TotalDays, 0)), 1);
    }

    private (DateOnly? From, DateOnly? To) Days(Period period)
    {
        var today = BusinessCalendar.Today(clock.GetUtcNow());
        var month = new DateOnly(today.Year, today.Month, 1);
        return period switch
        {
            Period.Today => (today, today),
            Period.ThisMonth => (month, today),
            Period.LastMonth => (month.AddMonths(-1), month.AddDays(-1)),
            Period.Last30Days => (today.AddDays(-29), today),
            Period.Last90Days => (today.AddDays(-89), today),
            Period.ThisYear => (new DateOnly(today.Year, 1, 1), today),
            _ => (null, null),
        };
    }

    /// <summary>The first moment of a day in Nigeria.</summary>
    private static DateTimeOffset Start(DateOnly day) => new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(1)).ToUniversalTime();

    private static void RequireAllowed(Actor actor)
    {
        if (actor is not { Organization.Role: StaffRole.InsurerAdmin or StaffRole.ProviderAdmin or StaffRole.Auditor, MustSetUpTwoSteps: false })
        {
            throw new DomainRuleException("This is for administrators and auditors.");
        }

        if (actor.Organization!.Role is StaffRole.ProviderAdmin)
        {
            _ = actor.RequireDuty(ClinicDuties.InsuranceDesk); // the totals come from claims
        }
    }

    private sealed class QuestionBudget(ActorTransaction transactions, NpgsqlDataSource source, Actor actor) : IModelBudget
    {
        public Task<Guid?> ReserveAsync(ModelRoute route, string model, decimal mostUsd, CancellationToken cancellationToken) =>
            transactions.RunAsync(actor.UserId, actor.Organization!.Id, database => database.Database
                .SqlQuery<Guid?>($"SELECT app.reserve_question({model}, {mostUsd}) AS \"Value\"").SingleAsync(cancellationToken), cancellationToken);

        public async Task SettleAsync(Guid callId, string outcome, ModelAnswer? answer, int milliseconds, CancellationToken cancellationToken)
        {
            await using var command = source.CreateCommand("SELECT app.settle_call($1, $2, $3, $4, $5, $6, $7)");
            CostNote.Fill(command, callId, outcome, answer, milliseconds);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
