using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ZubeClaim.Api.Endpoints;
using ZubeClaim.Application.Abstractions;

namespace ZubeClaim.Tests.Support;

/// <summary>Runs the real API in memory. Each test states what it changes; everything else is production code.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    // Port 1 has no database, so nothing here can reach a real one by accident.
    public const string UnreachableDatabase =
        "Host=127.0.0.1;Port=1;Database=none;Username=nobody;Password=test-only";

    public string EnvironmentName { get; init; } = "Testing";
    public bool? DatabaseReady { get; init; } = true;
    public bool AllowTestSignIn { get; init; }
    public IEndpointModule? ExtraEndpoints { get; init; }
    /// <summary>Uses the real test database instead of an address where nothing answers.</summary>
    public bool RealDatabase { get; init; }
    public int CredentialsPerMinute { get; init; } = 1000;
    public TimeProvider? Clock { get; init; }
    public string OutboxDirectory { get; } = Directory.CreateTempSubdirectory("zubeclaim-outbox-").FullName;
    public CapturedLogs Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting("ConnectionStrings:ZubeClaim", RealDatabase ? TestSettings.AppDatabase : UnreachableDatabase);
        builder.UseSetting("KeyProtection:CertificatePath", TestSettings.CertificatePath);
        builder.UseSetting("KeyProtection:CertificatePassword", TestSettings.CertificatePassword);
        builder.UseSetting("RateLimits:CredentialsPerMinute", CredentialsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimits:RequestsPerMinute", "100000");
        builder.UseSetting("Invitations:OutboxDirectory", OutboxDirectory);
        builder.UseSetting("Kestrel:Endpoints:LocalHttp:Url", "http://127.0.0.1:0");
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureTestServices(services =>
        {
            if (Clock is not null)
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(Clock);
            }

            if (DatabaseReady is { } ready && !RealDatabase)
            {
                services.RemoveAll<IDatabaseProbe>();
                services.AddSingleton<IDatabaseProbe>(new StubProbe(ready));
            }

            if (ExtraEndpoints is not null)
            {
                services.AddSingleton(ExtraEndpoints);
            }

            if (AllowTestSignIn)
            {
                services.AddAuthentication(TestSignInHandler.SchemeName)
                    .AddScheme<AuthenticationSchemeOptions, TestSignInHandler>(TestSignInHandler.SchemeName, null);
            }
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(OutboxDirectory))
        {
            Directory.Delete(OutboxDirectory, recursive: true);
        }
    }

    private sealed class StubProbe(bool ready) : IDatabaseProbe
    {
        public Task<bool> CanConnectAsync(CancellationToken cancellationToken) => Task.FromResult(ready);
    }
}
