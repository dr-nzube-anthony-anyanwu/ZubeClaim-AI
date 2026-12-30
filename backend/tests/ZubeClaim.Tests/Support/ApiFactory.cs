using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ZubeClaim.Api.Endpoints;
using ZubeClaim.Application.Abstractions;
using ZubeClaim.Application.Assistants;
using ZubeClaim.Application.Claims;
using ZubeClaim.Application.Intelligence;
using ZubeClaim.Application.Settlements;
using ZubeClaim.Infrastructure.Assistants;
using ZubeClaim.Infrastructure.Intelligence;
using ZubeClaim.Infrastructure.Settlements;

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
    public bool RealPasswordCost { get; init; }
    public int CredentialsPerMinute { get; init; } = 1000;
    public int AccessRequestsPerHour { get; init; } = 1000;
    public bool AccessRequestsOpen { get; init; } = true;
    public int OverviewsPerHour { get; init; } = 100;
    public bool OverviewOpen { get; init; } = true;
    public TimeProvider? Clock { get; init; }
    private readonly HashSet<string> _seenLetters = [];
    private string? _newestLetter;

    /// <summary>
    /// The letter that was not there before. Not the newest by time: this computer's clock can jump back between two letters.
    /// Only if several arrived since the last look does time decide.
    /// </summary>
    public string NewestLetter()
    {
        var added = Directory.GetFiles(OutboxDirectory).Where(f => !_seenLetters.Contains(f)).OrderBy(File.GetLastWriteTimeUtc).ToList();
        _seenLetters.UnionWith(added);
        return _newestLetter = added.LastOrDefault() ?? _newestLetter ?? throw new InvalidOperationException("No letter was written.");
    }

    public string OutboxDirectory { get; } = Directory.CreateTempSubdirectory("zubeclaim-outbox-").FullName;
    public string DocumentsDirectory { get; } = Directory.CreateTempSubdirectory("zubeclaim-documents-").FullName;
    public StubScanner Scanner { get; } = new();
    public StubReader Reader { get; } = new();
    public StubModel Model { get; } = new();
    public PaymentSwitch Payments { get; } = new();
    public CapturedLogs Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting("ConnectionStrings:ZubeClaim", RealDatabase ? TestSettings.AppDatabase : UnreachableDatabase);
        builder.UseSetting("KeyProtection:CertificatePath", TestSettings.CertificatePath);
        builder.UseSetting("KeyProtection:CertificatePassword", TestSettings.CertificatePassword);
        builder.UseSetting("RateLimits:CredentialsPerMinute", CredentialsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimits:RequestsPerMinute", "100000");
        builder.UseSetting("RateLimits:UploadsPerMinute", "100000");
        builder.UseSetting("RateLimits:AccessRequestsPerHour", AccessRequestsPerHour.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("BenefitOverview:MostPerHour", OverviewsPerHour.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("BenefitOverview:Enabled", OverviewOpen ? "true" : "false");
        builder.UseSetting("AccessRequests:Enabled", AccessRequestsOpen ? "true" : "false");
        builder.UseSetting("Documents:Directory", DocumentsDirectory);
        builder.UseSetting("ConnectionStrings:Worker", RealDatabase ? TestSettings.WorkerDatabase : string.Empty);
        builder.UseSetting("Invitations:OutboxDirectory", OutboxDirectory);
        builder.UseSetting("Kestrel:Endpoints:LocalHttp:Url", "http://127.0.0.1:0");
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureTestServices(services =>
        {
            if (!RealPasswordCost)
            {
                // The real cost makes every test account slow to create. SignInTests checks the real setting.
                services.PostConfigure<PasswordHasherOptions>(options => options.IterationCount = 1000);
            }

            // Tests start the background work themselves, one claim at a time, because they share one database.
            services.Remove(services.Single(s => s.ImplementationType == typeof(ClaimCheckWorker)));
            services.Remove(services.Single(s => s.ImplementationType == typeof(SummaryWorker)));
            services.Remove(services.Single(s => s.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService) && s.ImplementationFactory?.Method.ReturnType == typeof(ZubeClaim.Infrastructure.Organizations.AccessRequestCleaner)));
            services.Remove(services.Single(s => s.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService) && s.ImplementationFactory?.Method.ReturnType == typeof(ZubeClaim.Infrastructure.Authorizations.HoldCleaner)));
            services.RemoveAll<IModelGateway>();
            services.AddSingleton<IModelGateway>(Model);
            services.RemoveAll<IDocumentReader>();
            services.AddSingleton<IDocumentReader>(Reader);
            services.RemoveAll<IPaymentService>();
            services.AddScoped<SimulatedPaymentService>();
            services.AddScoped<IPaymentService>(provider => new UnreliablePayments(provider.GetRequiredService<SimulatedPaymentService>(), Payments));
            services.RemoveAll<IVirusScanner>();
            services.AddSingleton<IVirusScanner>(Scanner);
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
        foreach (var folder in new[] { OutboxDirectory, DocumentsDirectory }.Where(f => disposing && Directory.Exists(f)))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class StubProbe(bool ready) : IDatabaseProbe
    {
        public Task<bool> CanConnectAsync(CancellationToken cancellationToken) => Task.FromResult(ready);
    }
}
