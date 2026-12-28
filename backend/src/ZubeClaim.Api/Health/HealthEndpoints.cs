using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ZubeClaim.Api.Endpoints;

namespace ZubeClaim.Api.Health;

/// <summary>
/// Live: the process is running. Ready: it can also use the database.
/// These are the only public addresses, so they reveal one word and nothing else.
/// </summary>
public sealed class HealthEndpoints : IEndpointModule
{
    public const string LivePath = "/health/live";
    public const string ReadyPath = "/health/ready";
    public const string ReadyTag = "ready";

    public void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHealthChecks(LivePath, new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = WriteAsync,
        }).AllowAnonymous();

        endpoints.MapHealthChecks(ReadyPath, new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains(ReadyTag),
            ResponseWriter = WriteAsync,
        }).AllowAnonymous();
    }

    private static Task WriteAsync(HttpContext context, HealthReport report) =>
        context.Response.WriteAsJsonAsync(
            new HealthStatusResponse(report.Status == HealthStatus.Healthy ? "healthy" : "unavailable"));
}

public sealed record HealthStatusResponse(string Status);
