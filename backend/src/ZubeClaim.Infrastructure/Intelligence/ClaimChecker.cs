using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using ZubeClaim.Application.Claims;
using ZubeClaim.Application.Intelligence;
using ZubeClaim.Domain.Intelligence;

namespace ZubeClaim.Infrastructure.Intelligence;

/// <summary>The worker's own database connections. Empty when it is not set up; then no background work runs.</summary>
public sealed class WorkerDatabase(NpgsqlDataSource? source) : IAsyncDisposable
{
    public const string ConnectionStringName = "Worker";
    public NpgsqlDataSource? Source { get; } = source;
    public ValueTask DisposeAsync() => Source?.DisposeAsync() ?? ValueTask.CompletedTask;
}

/// <summary>
/// Looks at one submitted claim: first the clear rules, then the learned model, then the documents.
/// Every step can be repeated safely, so a crash in between only costs time.
/// </summary>
public sealed partial class ClaimChecker(WorkerDatabase database, IDocumentReader reader, IDocumentStore store, ILogger<ClaimChecker> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter() },
    };

    private sealed record DocumentToRead(Guid Id, string Sha256);
    private sealed record Facts(HintClaim Claim, decimal Limit, string MemberNumber, IReadOnlyList<HintClaim> Earlier, IReadOnlyList<DocumentToRead> Documents);

    /// <summary>False when there is nothing to do. A claim can be named, which only the tests use.</summary>
    public async Task<bool> RunOneAsync(CancellationToken cancellationToken, Guid? onlyClaim = null)
    {
        if (database.Source is not { } source || await TakeAsync(source, onlyClaim, cancellationToken) is not var (check, lease))
        {
            return false;
        }

        if (lease is not { } held)
        {
            return true; // tried too often; the database closed it
        }

        string outcome;
        try
        {
            outcome = await CheckAsync(source, check, held, cancellationToken) ? "Done" : "Later";
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            LogFailed(logger, (ex as PostgresException)?.SqlState ?? ex.GetType().Name);
            outcome = "Error";
        }

        try
        {
            await CallAsync(source, "SELECT app.worker_finish($1, $2, $3)", cancellationToken, check, held, outcome);
        }
        catch (PostgresException)
        {
            // Our time ran out and another worker has the claim now. It repeats the work.
        }

        return true;
    }

    private async Task<bool> CheckAsync(NpgsqlDataSource source, Guid check, Guid lease, CancellationToken cancellationToken)
    {
        await using var command = source.CreateCommand("SELECT app.worker_facts($1, $2)::text");
        command.Parameters.AddWithValue(check);
        command.Parameters.AddWithValue(lease);
        var facts = JsonSerializer.Deserialize<Facts>((string)(await command.ExecuteScalarAsync(cancellationToken))!, Json)!;

        // The clear rules need no other service, so they always come first.
        await SaveAsync(HintRules.Version, HintRules.Find(facts.Claim, facts.Earlier, facts.Limit));

        var complete = true;
        if (facts.Claim.Items.Count > 0)
        {
            var score = await reader.ScoreAsync(HintRules.Measure(facts.Claim, facts.Earlier, facts.Limit), cancellationToken);
            complete = score is not null;
            if (score is { StandsOut: true })
            {
                await SaveAsync(score.ModelVersion, [new FoundHint(HintKind.UnusualPattern, HintStrength.Notice, Detail: string.Join(",", score.MainReasons))]);
            }
        }

        var claimed = new ClaimedValues(facts.Claim.Clinic, facts.MemberNumber, facts.Claim.Day, facts.Claim.Total, facts.Claim.Items);
        foreach (var document in facts.Documents)
        {
            var content = await store.ReadAsync(document.Id, cancellationToken);
            var reading = content is null || !Convert.ToHexStringLower(SHA256.HashData(content)).Equals(document.Sha256, StringComparison.Ordinal)
                ? new Reading(ReadingStatus.Unreadable, 0, false, "missing", [])
                : await reader.ReadAsync(content, cancellationToken);
            if (reading is null)
            {
                complete = false;
                continue;
            }

            // The hint goes first: if we stop in between, the unread document brings us back here.
            if (DocumentComparison.Hint(reading, claimed) is { } hint)
            {
                await SaveAsync(reading.ReaderVersion, [hint]);
            }

            await CallAsync(source, "SELECT app.worker_save_reading($1, $2, $3, $4)", cancellationToken, check, lease, document.Id, new
            {
                reading.Status,
                reading.Pages,
                reading.UsedOcr,
                reading.ReaderVersion,
                values = reading.Values.Select((v, i) => new { position = i + 1, v.Name, v.Status, v.Value, v.Code, v.Quantity, v.Page, v.Quote, v.Confidence }),
            });
        }

        return complete;

        Task SaveAsync(string version, IReadOnlyList<FoundHint> hints) => hints.Count == 0
            ? Task.CompletedTask
            : CallAsync(source, "SELECT app.worker_save_hints($1, $2, $3, $4)", cancellationToken, check, lease, version,
                hints.Select(h => new { h.Kind, h.Strength, h.Detail, related = h.RelatedClaim }));
    }

    private static async Task<(Guid Check, Guid? Lease)?> TakeAsync(NpgsqlDataSource source, Guid? onlyClaim, CancellationToken cancellationToken)
    {
        await using var command = source.CreateCommand("SELECT check_id, lease FROM app.worker_take($1)");
        command.Parameters.Add(new NpgsqlParameter { Value = (object?)onlyClaim ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Uuid });
        await using var row = await command.ExecuteReaderAsync(cancellationToken);
        return await row.ReadAsync(cancellationToken)
            ? (row.GetGuid(0), await row.IsDBNullAsync(1, cancellationToken) ? null : row.GetGuid(1))
            : null;
    }

    private static async Task CallAsync(NpgsqlDataSource source, string sql, CancellationToken cancellationToken, params object[] values)
    {
        await using var command = source.CreateCommand(sql);
        foreach (var value in values)
        {
            command.Parameters.Add(value is Guid or string
                ? new NpgsqlParameter { Value = value }
                : new NpgsqlParameter { Value = JsonSerializer.Serialize(value, Json), NpgsqlDbType = NpgsqlDbType.Jsonb });
        }

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    [LoggerMessage(EventId = 2302, Level = LogLevel.Warning, Message = "A background check failed and will be tried again. Reason: {Reason}")]
    private static partial void LogFailed(ILogger logger, string reason);
}

/// <summary>Runs in the background while the API runs. One claim at a time, so it never competes with people for the computer.</summary>
public sealed partial class ClaimCheckWorker(ClaimChecker checker, WorkerDatabase database, ILogger<ClaimCheckWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (database.Source is null)
        {
            LogOff(logger);
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await checker.RunOneAsync(stoppingToken))
                {
                    continue;
                }
            }
            catch (Exception ex) when (ex is NpgsqlException or TimeoutException or InvalidOperationException)
            {
                // The database is away. The API reports that itself; we simply try again later.
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await Task.Delay(Pause, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    [LoggerMessage(EventId = 2303, Level = LogLevel.Information, Message = "Background checks are off: 'ConnectionStrings:Worker' is not set.")]
    private static partial void LogOff(ILogger logger);
}
