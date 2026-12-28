using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using ZubeClaim.Api.Endpoints;

namespace ZubeClaim.Tests.Support;

/// <summary>Endpoints a future developer might add. They are mapped the same way as real features.</summary>
public sealed class TestEndpoints : IEndpointModule
{
    public const string Forgotten = "/test/forgotten-security";
    public const string NeedsPermission = "/test/needs-permission";
    public const string Fails = "/test/fails/{id}";
    public const string ReadsBody = "/test/reads-body";
    public const string ExceptionMarker = "CANARY-EXCEPTION";

    public void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Forgotten, () => "should never be public");
        endpoints.MapGet(NeedsPermission, () => "allowed")
            .RequireAuthorization(policy => policy.RequireClaim("permission", "claims.approve"));
        endpoints.MapPost(Fails, (string id) =>
        {
            throw new InvalidOperationException($"{ExceptionMarker} Password=hunter2 {id}");
        });
        endpoints.MapPost(ReadsBody, async (HttpRequest request) =>
        {
            using var reader = new StreamReader(request.Body);
            return (await reader.ReadToEndAsync()).Length;
        });
    }
}
