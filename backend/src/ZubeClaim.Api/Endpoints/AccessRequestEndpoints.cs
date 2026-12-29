using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Organizations;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Api.Endpoints;

/// <summary>There is no role, status or organization ID to send. Anything extra in the request is ignored.</summary>
public sealed record AskForAccessRequest(
    [property: Required, EnumDataType(typeof(OrganizationType))] OrganizationType? Type,
    [property: Required, StringLength(200, MinimumLength = 2)] string OrganizationName,
    [property: Required, StringLength(100, MinimumLength = 2)] string City,
    [property: Required, StringLength(100, MinimumLength = 2)] string ContactName,
    [property: Required, StringLength(100, MinimumLength = 2)] string JobTitle,
    [property: Required, EmailAddress, StringLength(256)] string Email,
    bool MayActForOrganization);
public sealed record ApproveAccessRequest([property: Required, EnumDataType(typeof(VerificationMethod))] VerificationMethod? Verification);
public sealed record RefuseAccessRequest([property: Required, EnumDataType(typeof(AccessRefusal))] AccessRefusal? Reason);

public sealed class AccessRequestEndpoints(IConfiguration settings) : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        // The only address where somebody who is not signed in can leave data behind.
        var isOpen = settings.GetValue("AccessRequests:Enabled", true);
        endpoints.MapPost("/api/v1/access-requests", async Task<Results<Accepted, NotFound, StatusCodeHttpResult>> (
            AskForAccessRequest request, IAccessRequestService service, CancellationToken cancel) =>
        {
            if (!isOpen)
            {
                return TypedResults.NotFound();
            }

            var form = AccessRequestForm.Create(request.Type!.Value, request.OrganizationName, request.City, request.ContactName,
                request.JobTitle, request.Email, request.MayActForOrganization);
            return await service.SendAsync(form, cancel) ? TypedResults.Accepted((string?)null) : TypedResults.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }).AllowAnonymous().RequireRateLimiting(RateLimits.AccessRequests);

        var platform = endpoints.MapGroup("/api/v1/platform").RequireAuthorization(Policies.PlatformOperator);
        platform.MapGet("/access-requests", async (IActorAccessor actors, IAccessRequestService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.ListAsync(actors.Current!, cancel)));
        platform.MapPost("/access-requests/{id:guid}/approve", async (Guid id, ApproveAccessRequest request, IActorAccessor actors, IAccessRequestService service, CancellationToken cancel) =>
            Found(await service.ApproveAsync(actors.Current!, id, request.Verification!.Value, cancel)));
        platform.MapPost("/access-requests/{id:guid}/refuse", async (Guid id, RefuseAccessRequest request, IActorAccessor actors, IAccessRequestService service, CancellationToken cancel) =>
            Found(await service.RefuseAsync(actors.Current!, id, request.Reason!.Value, cancel)));
        platform.MapPost("/organizations/{id:guid}/invitation", async (Guid id, InviteMemberRequest request, IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
            Found(await service.InviteFirstAdministratorAsync(actors.Current!, id, request.Email, cancel))).RequireRateLimiting(RateLimits.Credentials);
    }

    private static Results<NoContent, NotFound> Found(bool found) => found ? TypedResults.NoContent() : TypedResults.NotFound();
}
