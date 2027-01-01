using System.Text.Json.Serialization;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using ZubeClaim.Api.Endpoints;
using ZubeClaim.Api.Errors;
using ZubeClaim.Api.Health;
using ZubeClaim.Api.Observability;
using ZubeClaim.Api.Security;
using ZubeClaim.Infrastructure;

// Settings are always read from beside the program. Started from another folder, .NET would otherwise find no
// settings file and quietly use its own defaults for the port, allowed hosts and logging.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options => options.UseUtcTimestamp = true);

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.Limits.MaxRequestBodySize = RequestLimits.MaxBodyBytes;
    kestrel.Limits.MaxRequestHeadersTotalSize = 16 * 1024;
    kestrel.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);
});
builder.Services.Configure<HostFilteringOptions>(options => options.IncludeFailureMessage = false);

builder.Services.AddSafeErrors();
builder.Services.AddDefaultDenyAuthorization();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddRateLimits();
builder.Services.AddValidation();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = RequestForgeryMiddleware.TokenHeader;
    options.Cookie.Name = "__Host-zubeclaim-csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.Path = "/";
});
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
// The website forwards requests from this computer and says whether the browser used HTTPS.
// .NET believes these headers only from the loopback address.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
});
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseReadiness>("database", tags: [HealthEndpoints.ReadyTag], timeout: TimeSpan.FromSeconds(5));
builder.Services.AddSingleton<IEndpointModule, HealthEndpoints>();
builder.Services.AddSingleton<IEndpointModule, FoundationEndpoints>();
builder.Services.AddSingleton<IEndpointModule, AccountEndpoints>();
builder.Services.AddSingleton<IEndpointModule, OrganizationEndpoints>();
builder.Services.AddSingleton<IEndpointModule, GuardianEndpoints>();
builder.Services.AddSingleton<IEndpointModule, AccessRequestEndpoints>();
builder.Services.AddSingleton<IEndpointModule, CoverageEndpoints>();
builder.Services.AddSingleton<IEndpointModule, ClaimEndpoints>();
builder.Services.AddSingleton<IEndpointModule, AuthorizationEndpoints>();
builder.Services.AddSingleton<IEndpointModule, WaitingEndpoints>();
builder.Services.AddSingleton<IEndpointModule, QuotationEndpoints>();
builder.Services.AddSingleton<IEndpointModule, ClinicMoneyEndpoints>();
builder.Services.AddSingleton<IEndpointModule, VisitEndpoints>();
builder.Services.AddSingleton<IEndpointModule, WorkEndpoints>();
builder.Services.AddSingleton<IEndpointModule, OutsideEndpoints>();
builder.Services.AddSingleton<IEndpointModule, OutsideMoneyEndpoints>();
builder.Services.AddSingleton<IEndpointModule, SettlementEndpoints>();
builder.Services.AddSingleton<IEndpointModule, PortalEndpoints>();
builder.Services.AddSingleton<IEndpointModule, HintEndpoints>();
builder.Services.AddSingleton<IEndpointModule, AssistantEndpoints>();

await using var app = builder.Build();

// Order matters: each step wraps the ones below it.
app.UseForwardedHeaders();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<RequestIdMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<RequestForgeryMiddleware>();

foreach (var module in app.Services.GetServices<IEndpointModule>())
{
    module.Map(app);
}

try
{
    // Check settings before the host starts, or .NET would log a full stack trace first.
    app.Services.GetRequiredService<IStartupValidator>().Validate();
}
catch (Exception ex) when (ex is OptionsValidationException ||
    ex is AggregateException { InnerExceptions: var all } && all.All(inner => inner is OptionsValidationException))
{
    // Missing or invalid required settings: stop with a clear, safe message. One problem arrives as a single
    // exception, several arrive together.
    var failures = ex is AggregateException several ? several.InnerExceptions : [ex];
    var problems = string.Join(" ", failures.Cast<OptionsValidationException>().SelectMany(failure => failure.Failures));
    StartupLog.InvalidConfiguration(app.Logger, problems);
    return 1;
}

await app.RunAsync();
return 0;

public partial class Program;
