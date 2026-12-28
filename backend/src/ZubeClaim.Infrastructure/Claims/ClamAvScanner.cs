using System.Buffers.Binary;
using System.Globalization;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ZubeClaim.Application.Claims;

namespace ZubeClaim.Infrastructure.Claims;

public sealed class ScannerOptions
{
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; }
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>A scanner with an old virus list gives false comfort, so its answers are not trusted.</summary>
    public int OldestListDays { get; set; } = 7;
}

/// <summary>
/// Talks to ClamAV. Only the exact answer "stream: OK" from a scanner with a recent virus list counts as clean.
/// Everything else, including silence and errors, keeps the file locked.
/// </summary>
public sealed partial class ClamAvScanner(
    IOptions<ScannerOptions> options, TimeProvider clock, ILogger<ClamAvScanner> logger) : IVirusScanner
{
    private const int ChunkBytes = 64 * 1024;

    public async Task<ScanAnswer> ScanAsync(ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSeconds));
        try
        {
            if (!IsRecent(await AskAsync("zVERSION\0", ReadOnlyMemory<byte>.Empty, limit.Token)))
            {
                LogUnavailable(logger, "OldVirusList");
                return ScanAnswer.Unavailable;
            }

            var answer = await AskAsync("zINSTREAM\0", content, limit.Token);
            if (answer == "stream: OK")
            {
                return ScanAnswer.Clean;
            }

            if (answer.StartsWith("stream: ", StringComparison.Ordinal) && answer.EndsWith(" FOUND", StringComparison.Ordinal))
            {
                return ScanAnswer.Infected;
            }

            LogUnavailable(logger, "UnexpectedAnswer");
            return ScanAnswer.Unavailable;
        }
        catch (Exception ex) when (ex is SocketException or IOException ||
            (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogUnavailable(logger, ex.GetType().Name);
            return ScanAnswer.Unavailable;
        }
    }

    private async Task<string> AskAsync(string command, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(options.Value.Host, options.Value.Port, cancellationToken);
        await using var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes(command), cancellationToken);
        if (command == "zINSTREAM\0")
        {
            var length = new byte[4];
            for (var sent = 0; sent < content.Length; sent += ChunkBytes)
            {
                var chunk = content.Slice(sent, Math.Min(ChunkBytes, content.Length - sent));
                BinaryPrimitives.WriteInt32BigEndian(length, chunk.Length);
                await stream.WriteAsync(length, cancellationToken);
                await stream.WriteAsync(chunk, cancellationToken);
            }

            await stream.WriteAsync(new byte[4], cancellationToken);
        }

        var buffer = new byte[1024];
        var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken);
        return Encoding.ASCII.GetString(buffer, 0, read).TrimEnd('\0', '\n');
    }

    // For example: ClamAV 1.5.5/27900/Mon Dec 28 09:24:11 2026
    private bool IsRecent(string version)
    {
        var parts = version.Split('/');
        return parts.Length == 3
            && DateTime.TryParseExact(parts[2], "ddd MMM d HH:mm:ss yyyy", CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date)
            && clock.GetUtcNow().UtcDateTime - date < TimeSpan.FromDays(options.Value.OldestListDays);
    }

    [LoggerMessage(EventId = 2101, Level = LogLevel.Warning, Message = "Virus scanner is unavailable. Reason: {Reason}")]
    private static partial void LogUnavailable(ILogger logger, string reason);
}
