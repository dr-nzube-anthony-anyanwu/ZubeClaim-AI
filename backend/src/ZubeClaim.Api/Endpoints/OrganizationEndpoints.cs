using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Organizations;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Api.Endpoints;

public sealed record RenameRequest([property: Required, StringLength(200, MinimumLength = 2)] string DisplayName);
public sealed record CreateOrganizationRequest(
    OrganizationType Type,
    [property: Required, StringLength(200, MinimumLength = 2)] string DisplayName,
    [property: Required, EmailAddress, StringLength(256)] string AdministratorEmail,
    [property: Required, EnumDataType(typeof(VerificationMethod))] VerificationMethod? Verification);
public sealed record InviteRequest([property: Required, EmailAddress, StringLength(256)] string Email, StaffRole Role);
public sealed record InviteMemberRequest([property: Required, EmailAddress, StringLength(256)] string Email);
public sealed record ChangeStaffRequest(StaffRole Role, MembershipStatus Status);

public sealed class OrganizationEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var organizations = endpoints.MapGroup("/api/v1/organizations").RequireAuthorization(Policies.Staff);
        organizations.MapGet("/", async (IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.ListAsync(actors.Current!, cancel)));
        organizations.MapGet("/{id:guid}", async (Guid id, IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
            Found(await service.GetAsync(actors.Current!, id, cancel)));
        organizations.MapPost("/", async (CreateOrganizationRequest request, IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
        {
            var created = await service.CreateAsync(
                actors.Current!, request.Type, request.DisplayName, request.AdministratorEmail, request.Verification!.Value, cancel);
            return TypedResults.Created($"/api/v1/organizations/{created.Id}", created);
        }).RequireAuthorization(Policies.PlatformOperator);

        var own = organizations.MapGroup("/{id:guid}").RequireAuthorization(Policies.OrganizationAdministrator);
        own.MapPatch("/", async (Guid id, RenameRequest request, IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
            Found(await service.RenameAsync(actors.Current!, id, request.DisplayName, cancel)));
        own.MapGet("/staff", async (Guid id, IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
            Found(await service.ListStaffAsync(actors.Current!, id, cancel)));
        own.MapPatch("/staff/{membershipId:guid}", ChangeStaffAsync);
        own.MapPost("/staff/{membershipId:guid}/reset-sign-in", async Task<Results<NoContent, NotFound>> (Guid id, Guid membershipId,
            IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
            await service.StartSignInResetAsync(actors.Current!, id, membershipId, cancel) switch
            {
                ResetOutcome.Sent => TypedResults.NoContent(),
                ResetOutcome.NotAllowed => throw new DomainRuleException(
                    "This person also belongs to another organization, so you cannot reset their sign-in."),
                _ => TypedResults.NotFound(),
            }).RequireRateLimiting(RateLimits.Credentials);
        own.MapPost("/invitations", async (Guid id, InviteRequest request, IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
            Found(await service.InviteAsync(actors.Current!, id, request.Email, request.Role, cancel)));

        // Any signed-in person may ask; only the insurer's own staff find anyone. Members use /api/v1/my instead.
        var members = endpoints.MapGroup("/api/v1/insured-members");
        members.MapGet("/", async (IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
            TypedResults.Ok(await service.ListInsuredMembersAsync(actors.Current!, cancel)));
        members.MapGet("/{id:guid}", async (Guid id, IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
            Found(await service.GetInsuredMemberAsync(actors.Current!, id, cancel)));
        var accounts = members.MapGroup("/{id:guid}/account").RequireAuthorization(Policies.InsurerAdministrator);
        accounts.MapPost("/", async Task<Results<NoContent, NotFound>> (Guid id, InviteMemberRequest request, IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
            await service.InviteMemberAsync(actors.Current!, id, request.Email, cancel) ? TypedResults.NoContent() : TypedResults.NotFound());
        accounts.MapDelete("/", async Task<Results<NoContent, NotFound>> (Guid id, IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
            await service.RemoveMemberAccountAsync(actors.Current!, id, cancel) ? TypedResults.NoContent() : TypedResults.NotFound());
    }

    private static async Task<Results<NoContent, NotFound>> ChangeStaffAsync(Guid id, Guid membershipId,
        ChangeStaffRequest request, IActorAccessor actors, IOrganizationService service, CancellationToken cancel) =>
        await service.ChangeStaffAsync(actors.Current!, id, membershipId, request.Role, request.Status, cancel)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();

    private static Results<Ok<T>, NotFound> Found<T>(T? value) where T : class =>
        value is null ? TypedResults.NotFound() : TypedResults.Ok(value);
}
