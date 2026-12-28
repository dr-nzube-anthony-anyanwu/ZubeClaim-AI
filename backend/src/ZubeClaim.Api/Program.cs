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

var builder = WebApplication.CreateBuilder(args);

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
catch (OptionsValidationException ex)
{
    // Missing or invalid required settings: stop with a clear, safe message.
    var problems = string.Join(" ", ex.Failures);
    StartupLog.InvalidConfiguration(app.Logger, problems);
    return 1;
}

await app.RunAsync();
return 0;

public partial class Program;
