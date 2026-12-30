using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using ZubeClaim.Application.Assistants;
using ZubeClaim.Domain.Assistants;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Intelligence;
using ZubeClaim.Infrastructure.Intelligence;

namespace ZubeClaim.Infrastructure.Assistants;

/// <summary>Takes one requested summary, runs the assistants and stores the result. It uses the worker's account, which cannot open a table.</summary>
public sealed partial class SummaryRunner(WorkerDatabase database, IModelGateway gateway, ILogger<SummaryRunner> logger)
{
    /// <summary>Everything together, however many calls are made.</summary>
    private static readonly TimeSpan LongestJob = TimeSpan.FromSeconds(60);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed record Span(DateOnly From, DateOnly? To);
    private sealed record EnrollmentRow(DateOnly From, DateOnly To, DateOnly First, DateOnly PlanFrom, DateOnly PlanTo);
    private sealed record ServiceRow(string Code, bool IsCovered, decimal Price, decimal MemberPercent, int WaitingDays,
        decimal? MemberFixed, Guid? BenefitId, int? UnitsLeft, decimal? AmountLeft,
        bool AuthorizationMissing = false, Guid? AuthorizedLine = null, int? AuthorizedUnits = null, decimal? AuthorizedCap = null, decimal? AuthorizedAmount = null,
        EyeSide Eye = EyeSide.NotStated, GlassesPart Part = GlassesPart.None, int? FramesLeft = null, int? LensesLeft = null, Guid? LargerId = null, decimal? LargerLeft = null)
    {
        public BenefitRoom Room(Guid benefit) => new(benefit, string.Empty, UnitsLeft, AmountLeft, FramesLeft, LensesLeft, LargerId is { } above ? new LargerRoom(above, string.Empty, LargerLeft) : null);
    }
    private sealed record HintRow(HintKind Kind, HintStrength Strength, bool Answered);
    private sealed record ValueRow(ValueName Name, ValueStatus Status, string? Value, string? Code, int? Quantity);
    private sealed record DocumentRow(ReadingStatus? Status, IReadOnlyList<ValueRow> Values);
    private sealed record Row(HintClaim Claim, string MemberNumber, int Version, int DaysUntilSubmitted, decimal SecondApprovalAbove, decimal LimitLeft, decimal? EarlierAllowed,
        Span? Contract, EnrollmentRow Enrollment, IReadOnlyList<ServiceRow> Services, bool Checking, IReadOnlyList<HintRow> Hints, IReadOnlyList<DocumentRow> Documents);

    public async Task<bool> RunOneAsync(CancellationToken cancellationToken, Guid? onlyClaim = null)
    {
        if (database.Source is not { } source || await TakeAsync(source, onlyClaim, cancellationToken) is not { } job)
        {
            return false;
        }

        if (job.Lease is not { } lease)
        {
            return true;
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(LongestJob);
        try
        {
            var session = job.Id.ToString("N");
            var saved = job.Checkpoint is null ? null : JsonSerializer.Deserialize<Saved>(job.Checkpoint, Json);
            var draft = saved?.Draft; // finished before, but the result could not be stored: nothing is asked or paid again
            if (draft is null)
            {
                SummaryDraft? written = null;
                var store = new JobCheckpointStore(session, job.CheckpointId is null ? null : new CheckpointInfo(session, job.CheckpointId), saved?.Step,
                    (id, step) => CallAsync(source, "SELECT app.worker_save_checkpoint($1, $2, $3, $4)", limit.Token, job.Id, lease, id, new Saved(step, written)));
                var facts = await ScalarAsync(source, "SELECT app.worker_summary_facts($1, $2)::text", limit.Token, job.Id, lease);
                var start = Minimize(JsonSerializer.Deserialize<Row>((string)facts!, Json)!);
                var workflow = SummaryWorkflow.Build(gateway, new JobBudget(source, job.Id, lease), done => written = done);
                draft = await SummaryWorkflow.RunAsync(workflow, start, store, session, limit.Token);
            }

            await CallAsync(source, "SELECT app.worker_save_summary($1, $2, $3)", cancellationToken, job.Id, lease, new
            {
                promptVersion = SummaryPrompt.Version, draft.Route, draft.Model, draft.Provider, draft.WhyBuiltIn, draft.Facts, draft.Sentences, draft.CostUsd, draft.Milliseconds,
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogFailed(logger, (ex as PostgresException)?.SqlState ?? ex.GetType().Name);
            try
            {
                await CallAsync(source, "SELECT app.worker_fail_summary($1, $2)", cancellationToken, job.Id, lease);
            }
            catch (PostgresException)
            {
                // Our time ran out and the work belongs to someone else.
            }
        }

        return true;
    }

    /// <summary>Compares names and numbers here, inside our program, and passes on only the results.</summary>
    private static SummaryCase Minimize(Row row)
    {
        var services = row.Services.ToDictionary(s => (s.Code, s.Eye));
        var unlisted = 0;
        var lines = row.Claim.Items.Select(item =>
        {
            var service = services.GetValueOrDefault((item.Code, item.Eye));
            var answer = CoverageEvaluator.Evaluate(new CoverageFacts(row.Contract is { } c ? new DatePeriod(c.From, c.To) : null,
                new EnrollmentFacts(new DatePeriod(row.Enrollment.From, row.Enrollment.To), row.Enrollment.First, new DatePeriod(row.Enrollment.PlanFrom, row.Enrollment.PlanTo)),
                service is null ? null : new ServiceFacts(service.IsCovered, service.Price, new MemberShare(service.MemberPercent, service.MemberFixed), service.WaitingDays,
                    service.BenefitId is { } benefit ? service.Room(benefit) : null,
                    service.AuthorizedLine is { } agreed ? new AuthorizedService(agreed, service.AuthorizedUnits!.Value, service.AuthorizedCap!.Value, service.AuthorizedAmount!.Value) : null,
                    service.AuthorizationMissing, service.Part)), row.Claim.Day);
            // A code that is not in the plan was typed by the clinic and could hold anything, so it gets a neutral name.
            return (item.Code, Line: new SummaryLine(service is null ? $"Unlisted service {++unlisted}" : item.Code, item.Quantity, item.UnitPrice, service?.Price, answer.Outcome, answer.Reason, service?.BenefitId is { } id ? service.Room(id).PiecesLeft(service.Part) : null, service?.BenefitId is { } of ? service.Room(of).MoneyLeft : null));
        }).ToList();
        var labels = lines.GroupBy(l => l.Code).ToDictionary(g => g.Key, g => g.First().Line.Label);
        var claimed = new ClaimedValues(row.Claim.Clinic, row.MemberNumber, row.Claim.Day, row.Claim.Total, row.Claim.Items);
        var documents = row.Documents.Select(d => new SummaryDocument(d.Status,
            [.. d.Values.Where(v => Compare(v) is Agreement.Differs).Select(v => v.Name)],
            [.. d.Values.Where(v => v.Status is not ValueStatus.Found).Select(v => v.Name)],
            [.. d.Values.Where(v => v is { Name: ValueName.Item, Code: not null } && labels.ContainsKey(v.Code)).Select(v => labels[v.Code!])])).ToList();
        return new SummaryCase([.. lines.Select(l => l.Line)], row.Claim.Total, row.Claim.Expected, row.LimitLeft, row.SecondApprovalAbove, row.DaysUntilSubmitted, row.Version,
            row.EarlierAllowed, documents, [.. row.Hints.Select(h => new SummaryHint(h.Kind, h.Strength, h.Answered))], row.Checking);

        Agreement Compare(ValueRow v) => DocumentComparison.Compare(new ReadValue(v.Name, v.Status, v.Value, null, null, null, v.Code, v.Quantity), claimed);
    }

    /// <summary>The framework's own step, and the finished text as soon as there is one.</summary>
    private sealed record Saved(JsonElement Step, SummaryDraft? Draft);
    private sealed record Job(Guid Id, Guid? Lease, string? CheckpointId, string? Checkpoint);

    private static async Task<Job?> TakeAsync(NpgsqlDataSource source, Guid? onlyClaim, CancellationToken cancellationToken)
    {
        await using var command = source.CreateCommand("SELECT job_id, lease, checkpoint_id, checkpoint FROM app.worker_take_summary($1)");
        command.Parameters.Add(new NpgsqlParameter { Value = (object?)onlyClaim ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Uuid });
        await using var row = await command.ExecuteReaderAsync(cancellationToken);
        return await row.ReadAsync(cancellationToken)
            ? new Job(row.GetGuid(0), row[1] as Guid?, row[2] as string, row[3] as string)
            : null;
    }

    private static NpgsqlCommand Prepare(NpgsqlDataSource source, string sql, object[] values)
    {
        var command = source.CreateCommand(sql);
        foreach (var value in values)
        {
            command.Parameters.Add(value is Guid or string or decimal
                ? new NpgsqlParameter { Value = value }
                : new NpgsqlParameter { Value = JsonSerializer.Serialize(value, Json), NpgsqlDbType = NpgsqlDbType.Jsonb });
        }

        return command;
    }

    private static async Task CallAsync(NpgsqlDataSource source, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = Prepare(source, sql, values);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<object?> ScalarAsync(NpgsqlDataSource source, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = Prepare(source, sql, values);
        return await command.ExecuteScalarAsync(cancellationToken) is var found && found is DBNull ? null : found;
    }

    /// <summary>Spends money only in the name of the job this worker holds.</summary>
    private sealed class JobBudget(NpgsqlDataSource source, Guid job, Guid lease) : IModelBudget
    {
        public async Task<Guid?> ReserveAsync(ModelRoute route, string model, decimal mostUsd, CancellationToken cancellationToken) =>
            await ScalarAsync(source, "SELECT app.worker_reserve_call($1, $2, $3, $4, $5)", cancellationToken, job, lease, route.ToString(), model, mostUsd) as Guid?;

        public async Task SettleAsync(Guid callId, string outcome, ModelAnswer? answer, int milliseconds, CancellationToken cancellationToken)
        {
            await using var command = source.CreateCommand("SELECT app.settle_call($1, $2, $3, $4, $5, $6, $7)");
            CostNote.Fill(command, callId, outcome, answer, milliseconds);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    [LoggerMessage(EventId = 2402, Level = LogLevel.Warning, Message = "A summary failed and will be tried again. Reason: {Reason}")]
    private static partial void LogFailed(ILogger logger, string reason);
}

internal static class CostNote
{
    public static void Fill(NpgsqlCommand command, Guid callId, string outcome, ModelAnswer? answer, int milliseconds)
    {
        command.Parameters.AddWithValue(callId);
        command.Parameters.AddWithValue(outcome);
        Add(answer?.Provider, NpgsqlDbType.Varchar);
        Add(answer?.InputTokens, NpgsqlDbType.Integer);
        Add(answer?.OutputTokens, NpgsqlDbType.Integer);
        Add(answer?.CostUsd, NpgsqlDbType.Numeric); // unknown cost stays empty and then counts in full
        command.Parameters.AddWithValue(milliseconds);

        void Add(object? value, NpgsqlDbType type) => command.Parameters.Add(new NpgsqlParameter { Value = value ?? DBNull.Value, NpgsqlDbType = type });
    }
}

public sealed class SummaryWorker(SummaryRunner runner, WorkerDatabase database) : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1); // somebody pressed a button and is waiting

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (database.Source is not null && !stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await runner.RunOneAsync(stoppingToken))
                {
                    continue;
                }
            }
            catch (Exception ex) when (ex is NpgsqlException or TimeoutException or InvalidOperationException)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing); // the database is away
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await Task.Delay(Pause, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }
}
