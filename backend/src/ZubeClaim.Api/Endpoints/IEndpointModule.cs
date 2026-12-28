namespace ZubeClaim.Api.Endpoints;

/// <summary>Each feature maps its own endpoints. Everything mapped is private unless it says otherwise.</summary>
public interface IEndpointModule
{
    void Map(IEndpointRouteBuilder endpoints);
}
