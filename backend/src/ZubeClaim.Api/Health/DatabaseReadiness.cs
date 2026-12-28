using Microsoft.Extensions.Diagnostics.HealthChecks;
using ZubeClaim.Application.Abstractions;

namespace ZubeClaim.Api.Health;

public sealed class DatabaseReadiness(IDatabaseProbe probe) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        return await probe.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy();
    }
}
