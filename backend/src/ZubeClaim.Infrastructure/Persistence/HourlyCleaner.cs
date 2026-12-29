using Microsoft.Extensions.Hosting;
using Npgsql;
using ZubeClaim.Infrastructure.Intelligence;

namespace ZubeClaim.Infrastructure.Persistence;

/// <summary>Calls one prepared database function every hour, with the account that can do nothing else.</summary>
public abstract class HourlyCleaner(WorkerDatabase database, string call) : BackgroundService
{
    public async Task<int> RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var command = database.Source!.CreateCommand(call);
        return (int)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (database.Source is not null && !stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is NpgsqlException or TimeoutException or InvalidOperationException)
            {
                // The database is away. The API reports that itself; the next hour tries again.
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromHours(1), stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }
}
