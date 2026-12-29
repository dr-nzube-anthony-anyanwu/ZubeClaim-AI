using Microsoft.Extensions.Logging;
using Npgsql;
using ZubeClaim.Application.Abstractions;

namespace ZubeClaim.Infrastructure.Persistence;

/// <summary>
/// Answers one question: can the API use the database right now? A database outage is an expected
/// condition, so it returns false instead of throwing.
/// </summary>
public sealed partial class PostgresProbe(NpgsqlDataSource dataSource, ILogger<PostgresProbe> logger) : IDatabaseProbe
{
    private const int Unknown = 0, Available = 1, Unavailable = 2;
    private int _lastState = Unknown;

    public async Task<bool> CanConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var command = dataSource.CreateCommand("SELECT 1");
            command.CommandTimeout = 3;
            var ready = await command.ExecuteScalarAsync(cancellationToken) is 1;
            Report(ready, "UnexpectedAnswer");
            return ready;
        }
        catch (PostgresException ex)
        {
            // The server answered but refused. SqlState is a fixed five-character code, safe to log.
            Report(false, ex.SqlState);
            return false;
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException)
        {
            Report(false, "Unreachable");
            return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            Report(false, "Timeout");
            return false;
        }
    }

    // Logs only when the state changes, so frequent health checks do not flood the log.
    private void Report(bool ready, string reason)
    {
        var state = ready ? Available : Unavailable;
        if (Interlocked.Exchange(ref _lastState, state) == state)
        {
            return;
        }

        if (ready)
        {
            LogAvailable(logger);
        }
        else
        {
            LogUnavailable(logger, reason);
        }
    }

    [LoggerMessage(EventId = 2001, Level = LogLevel.Information, Message = "Database is available.")]
    private static partial void LogAvailable(ILogger logger);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Warning, Message = "Database is unavailable. Reason: {Reason}")]
    private static partial void LogUnavailable(ILogger logger, string reason);
}
