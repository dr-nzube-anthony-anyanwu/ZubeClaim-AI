using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ZubeClaim.Tests.Support;

/// <summary>Starts the compiled API as a separate program, the way it really runs.</summary>
public sealed class ApiProcess : IAsyncDisposable
{
    private readonly Process _process;
    private readonly StringBuilder _output = new();

    private ApiProcess(Process process, int port)
    {
        _process = process;
        Port = port;
        Client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(10) };
    }

    public int Port { get; }
    public HttpClient Client { get; }
    public bool HasExited => _process.HasExited;

    public string Output
    {
        get { lock (_output) { return _output.ToString(); } }
    }

    public static ApiProcess Start(string? connectionString, string? certificatePassword = null)
    {
        var port = FreePort();
        var start = new ProcessStartInfo("dotnet", [typeof(Program).Assembly.Location])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            // An empty folder, so no local settings file can influence the result.
            WorkingDirectory = Directory.CreateTempSubdirectory("zubeclaim-api-").FullName,
        };
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        start.Environment["Kestrel__Endpoints__LocalHttp__Url"] = $"http://127.0.0.1:{port}";
        start.Environment["KeyProtection__CertificatePath"] = TestSettings.CertificatePath;
        start.Environment["KeyProtection__CertificatePassword"] = certificatePassword ?? TestSettings.CertificatePassword;
        start.Environment["Documents__Directory"] = "/tmp/zubeclaim-not-used";
        start.Environment.Remove("ConnectionStrings__ZubeClaim");
        if (connectionString is not null)
        {
            start.Environment["ConnectionStrings__ZubeClaim"] = connectionString;
        }

        var api = new ApiProcess(new Process { StartInfo = start }, port);
        api._process.OutputDataReceived += api.Collect;
        api._process.ErrorDataReceived += api.Collect;
        api._process.Start();
        api._process.BeginOutputReadLine();
        api._process.BeginErrorReadLine();
        return api;
    }

    public async Task WaitUntilLiveAsync()
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            Assert.False(HasExited, $"The API stopped during startup:\n{Output}");
            try
            {
                using var response = await Client.GetAsync("/health/live", TestContext.Current.CancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
                // Not listening yet.
            }

            await Task.Delay(200, TestContext.Current.CancellationToken);
        }

        Assert.Fail($"The API did not start in time:\n{Output}");
    }

    public async Task<int> WaitForExitAsync()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await _process.WaitForExitAsync(limit.Token);
        return _process.ExitCode;
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        if (!_process.HasExited)
        {
            _process.Kill();
            await _process.WaitForExitAsync(CancellationToken.None);
        }

        Directory.Delete(_process.StartInfo.WorkingDirectory, recursive: true);
        _process.Dispose();
    }

    private void Collect(object sender, DataReceivedEventArgs e)
    {
        lock (_output) { _output.AppendLine(e.Data); }
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
