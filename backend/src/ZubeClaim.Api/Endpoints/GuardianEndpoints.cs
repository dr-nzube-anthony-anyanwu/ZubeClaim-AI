using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Organizations;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Api.Endpoints;

public sealed record GuardianLinkRequest(Guid ChildId, Guid GuardianId,
    [property: Required, EnumDataType(typeof(GuardianRelation))] GuardianRelation? Relation,
    [property: Required, EnumDataType(typeof(GuardianProof))] GuardianProof? Proof);

/// <summary>Only the insurer's administrator says who is a child's parent or guardian. Nobody can ask for it here themselves.</summary>
public sealed class GuardianEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var links = endpoints.MapGroup("/api/v1/guardian-links").RequireAuthorization(Policies.InsurerAdministrator);
        links.MapGet("/", async (IActorAccessor actors, IGuardianService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.ListAsync(actors.Current!, cancel)));
        links.MapPost("/", async Task<Results<Created<CreatedResponse>, NotFound>> (GuardianLinkRequest request, IActorAccessor actors, IGuardianService service, CancellationToken cancel) =>
            await service.LinkAsync(actors.Current!, request.ChildId, request.GuardianId, request.Relation!.Value, request.Proof!.Value, cancel) is { } id
                ? TypedResults.Created((string?)null, new CreatedResponse(id))
                : TypedResults.NotFound());
        links.MapPost("/{id:guid}/end", async Task<Results<NoContent, NotFound>> (Guid id, IActorAccessor actors, IGuardianService service, CancellationToken cancel) =>
            await service.EndAsync(actors.Current!, id, cancel) ? TypedResults.NoContent() : TypedResults.NotFound());
    }
}
