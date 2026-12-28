using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ZubeClaim.Application.Claims;
using ZubeClaim.Infrastructure.Claims;

namespace ZubeClaim.Tests.Claims;

/// <summary>Checks how we treat every kind of answer from the scanner. Only one exact answer may mean clean.</summary>
public sealed class ClamAvScannerTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("stream: OK", 0, ScanAnswer.Clean)]
    [InlineData("stream: Eicar-Test-Signature FOUND", 0, ScanAnswer.Infected)]
    [InlineData("INSTREAM size limit exceeded. ERROR", 0, ScanAnswer.Unavailable)]
    [InlineData("stream: OK maybe", 0, ScanAnswer.Unavailable)]
    [InlineData("OK", 0, ScanAnswer.Unavailable)]
    [InlineData("", 0, ScanAnswer.Unavailable)]
    [InlineData("stream: OK", 8, ScanAnswer.Unavailable)] // an eight-day-old virus list
    public async Task Only_a_clear_answer_from_an_up_to_date_scanner_means_clean(string answer, int listAgeDays, ScanAnswer expected)
    {
        var date = DateTime.UtcNow.AddDays(-listAgeDays).ToString("ddd MMM d HH:mm:ss yyyy", CultureInfo.InvariantCulture);
        using var server = new FakeScanner($"ClamAV 1.5.5/27900/{date}", answer);
        var content = new byte[150_000];
        content[^1] = 7;

        Assert.Equal(expected, await Scanner(server.Port).ScanAsync(content, Cancel));
        if (listAgeDays == 0)
        {
            Assert.Equal(content, server.Received);
        }
    }

    [Theory]
    [InlineData("ClamAV 1.5.5")]
    [InlineData("ClamAV 1.5.5/27900/not a date")]
    [InlineData("")]
    public async Task Unknown_virus_list_age_is_not_trusted(string version)
    {
        using var server = new FakeScanner(version, "stream: OK");
        Assert.Equal(ScanAnswer.Unavailable, await Scanner(server.Port).ScanAsync(new byte[10], Cancel));
    }

    [Fact]
    public async Task Stopped_or_silent_scanner_is_unavailable()
    {
        Assert.Equal(ScanAnswer.Unavailable, await Scanner(1).ScanAsync(new byte[10], Cancel));
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        Assert.Equal(ScanAnswer.Unavailable, await Scanner(((IPEndPoint)silent.LocalEndpoint).Port).ScanAsync(new byte[10], Cancel));
    }

    private static ClamAvScanner Scanner(int port) => new(
        Options.Create(new ScannerOptions { Port = port, TimeoutSeconds = 2 }), TimeProvider.System, NullLogger<ClamAvScanner>.Instance);

    private sealed class FakeScanner : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

        public FakeScanner(string version, string answer)
        {
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    using var client = await _listener.AcceptTcpClientAsync();
                    await using var stream = client.GetStream();
                    var command = new StringBuilder();
                    for (int b; (b = stream.ReadByte()) > 0;)
                    {
                        command.Append((char)b);
                    }

                    if (command.ToString() == "zINSTREAM")
                    {
                        using var received = new MemoryStream();
                        var length = new byte[4];
                        while (true)
                        {
                            await stream.ReadExactlyAsync(length);
                            var size = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(length);
                            if (size == 0)
                            {
                                break;
                            }

                            var chunk = new byte[size];
                            await stream.ReadExactlyAsync(chunk);
                            received.Write(chunk);
                        }

                        Received = received.ToArray();
                    }

                    await stream.WriteAsync(Encoding.ASCII.GetBytes((command.ToString() == "zVERSION" ? version : answer) + "\0"));
                }
            });
        }

        public int Port { get; }
        public byte[]? Received { get; private set; }
        public void Dispose() => _listener.Dispose();
    }
}
