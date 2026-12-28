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
    public CapturedLogs Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting("ConnectionStrings:ZubeClaim", UnreachableDatabase);
        builder.UseSetting("Kestrel:Endpoints:LocalHttp:Url", "http://127.0.0.1:0");
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureTestServices(services =>
        {
            if (DatabaseReady is { } ready)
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

    private sealed class StubProbe(bool ready) : IDatabaseProbe
    {
        public Task<bool> CanConnectAsync(CancellationToken cancellationToken) => Task.FromResult(ready);
    }
}
