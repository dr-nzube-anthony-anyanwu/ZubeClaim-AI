namespace ZubeClaim.Api.Endpoints;

/// <summary>
/// A test address that proves anonymous requests are refused. It has no security attribute on purpose:
/// the refusal comes from the default-deny policy. It is not mapped outside development and testing.
/// </summary>
public sealed class FoundationEndpoints(IHostEnvironment environment) : IEndpointModule
{
    public const string ProtectedPath = "/api/v1/foundation/protected";

    public void Map(IEndpointRouteBuilder endpoints)
    {
        if (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
        {
            endpoints.MapGet(ProtectedPath, () => TypedResults.NoContent());
        }
    }
}
