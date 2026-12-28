using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace ZubeClaim.Api.Security;

public static class RateLimits
{
    /// <summary>For anything that checks a password, code or invitation.</summary>
    public const string Credentials = nameof(Credentials);

    public static IServiceCollection AddRateLimits(this IServiceCollection services)
    {
        services.AddOptions<RateLimitOptions>().BindConfiguration("RateLimits")
            .Validate(options => options is { CredentialsPerMinute: > 0, RequestsPerMinute: > 0 }, "RateLimits must be positive.")
            .ValidateOnStart();
        return services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                PerCaller(context, options => options.RequestsPerMinute));
            limiter.AddPolicy(Credentials, context => PerCaller(context, options => options.CredentialsPerMinute));
        });
    }

    private static RateLimitPartition<string> PerCaller(HttpContext context, Func<RateLimitOptions, int> limit)
    {
        var settings = context.RequestServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<RateLimitOptions>>();
        return RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit(settings.Value),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            });
    }
}

public sealed class RateLimitOptions
{
    public int CredentialsPerMinute { get; set; } = 10;
    public int RequestsPerMinute { get; set; } = 600;
}
