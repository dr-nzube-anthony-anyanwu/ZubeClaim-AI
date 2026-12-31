using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using ZubeClaim.Api.Security;
using ZubeClaim.Application.Organizations;
using ZubeClaim.Application.Portals;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Identity;

namespace ZubeClaim.Api.Endpoints;

public sealed record SignInRequest(
    [property: Required, EmailAddress, StringLength(256)] string Email,
    [property: Required, StringLength(128)] string Password,
    [property: StringLength(12)] string? Code,
    [property: StringLength(40)] string? RecoveryCode);
public sealed record PasswordRequest([property: Required, StringLength(128)] string Password);
public sealed record CodeRequest([property: Required, StringLength(12)] string Code);
public sealed record ChangePasswordRequest(
    [property: Required, StringLength(128)] string CurrentPassword,
    [property: Required, StringLength(128)] string NewPassword);
public sealed record AcceptInvitationRequest(
    [property: Required, StringLength(100)] string Token,
    [property: StringLength(100, MinimumLength = 2)] string? DisplayName,
    [property: StringLength(128)] string? Password);
public sealed record FinishResetRequest(
    [property: Required, StringLength(100)] string Token,
    [property: Required, StringLength(128)] string NewPassword);
public sealed record SwitchOrganizationRequest(Guid OrganizationId);

public sealed record CsrfResponse(string Token);
public sealed record StepResponse(string Next);
public sealed record TwoStepSecretResponse(string Secret, string AuthenticatorUri);
public sealed record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes);
public sealed record ActiveOrganizationResponse(Guid Id, OrganizationType Type, StaffRole Role, IReadOnlyList<ClinicDuties> Duties);
public sealed record MembershipResponse(Guid OrganizationId, string OrganizationName, OrganizationType Type, StaffRole Role);
public sealed record MeResponse(
    string DisplayName, string Email, bool TwoStepsEnabled, bool MustSetUpTwoSteps,
    ActiveOrganizationResponse? Organization, IReadOnlyList<MembershipResponse> Memberships, bool IsMember, bool UsedTwoSteps);

public sealed class AccountEndpoints : IEndpointModule
{
    public void Map(IEndpointRouteBuilder endpoints)
    {
        var auth = endpoints.MapGroup("/api/v1/auth");
        auth.MapGet("/csrf", GetToken).AllowAnonymous();
        auth.MapPost("/sign-in", SignInAsync).AllowAnonymous().RequireRateLimiting(RateLimits.Credentials);
        auth.MapPost("/accept-invitation", AcceptAsync).AllowAnonymous().RequireRateLimiting(RateLimits.Credentials);
        auth.MapPost("/finish-reset", FinishResetAsync).AllowAnonymous().RequireRateLimiting(RateLimits.Credentials);
        auth.MapPost("/sign-out", (IActorAccessor actors, AccountService accounts, HttpContext context) =>
            SignOutAsync(actors, accounts, context, everywhere: false));
        auth.MapPost("/sign-out-everywhere", (IActorAccessor actors, AccountService accounts, HttpContext context) =>
            SignOutAsync(actors, accounts, context, everywhere: true));
        auth.MapPost("/two-steps/begin", BeginTwoStepsAsync).RequireRateLimiting(RateLimits.Credentials);
        auth.MapPost("/two-steps/finish", FinishTwoStepsAsync).RequireRateLimiting(RateLimits.Credentials);
        auth.MapPost("/change-password", ChangePasswordAsync).RequireRateLimiting(RateLimits.Credentials);
        endpoints.MapGet("/api/v1/me", MeAsync);
        endpoints.MapPost("/api/v1/me/active-organization", SwitchAsync);
    }

    private static Results<Ok<CsrfResponse>, BadRequest> GetToken(HttpContext context, IAntiforgery antiforgery) =>
        // The cookies are for HTTPS only, so plain HTTP cannot be used to sign in.
        context.Request.IsHttps
            ? TypedResults.Ok(new CsrfResponse(antiforgery.GetAndStoreTokens(context).RequestToken!))
            : TypedResults.BadRequest();

    private static async Task<Results<Ok<StepResponse>, UnauthorizedHttpResult>> SignInAsync(
        SignInRequest request, AccountService accounts, HttpContext context, CancellationToken cancellationToken)
    {
        var result = await accounts.SignInAsync(
            request.Email, request.Password, request.Code, request.RecoveryCode, cancellationToken);
        if (result.Outcome is SignInOutcome.CodeNeeded)
        {
            return TypedResults.Ok(new StepResponse("code"));
        }

        if (result.Session is null)
        {
            return TypedResults.Unauthorized();
        }

        await SessionCookie.SignInAsync(context, result.Session);
        return TypedResults.Ok(new StepResponse("done"));
    }

    private static async Task<Results<Ok<StepResponse>, ValidationProblem, NotFound>> AcceptAsync(
        AcceptInvitationRequest request, IActorAccessor actors, AccountService accounts, HttpContext context,
        CancellationToken cancellationToken)
    {
        if (actors.Current is null && (string.IsNullOrWhiteSpace(request.DisplayName) || string.IsNullOrEmpty(request.Password)))
        {
            return Problem("displayName", "Enter your name and choose a password.");
        }

        var result = await accounts.AcceptInvitationAsync(
            request.Token, request.DisplayName, request.Password, actors.Current?.UserId, cancellationToken);
        switch (result.Outcome)
        {
            case AcceptOutcome.PasswordRefused:
                return Problem("password", [.. result.Problems!]);
            case AcceptOutcome.SignInFirst:
                return TypedResults.Ok(new StepResponse("sign-in"));
            case AcceptOutcome.Accepted:
                if (result.Session is not null)
                {
                    await SessionCookie.SignInAsync(context, result.Session);
                }

                return TypedResults.Ok(new StepResponse("done"));
            default:
                return TypedResults.NotFound();
        }
    }

    private static async Task<Results<NoContent, ValidationProblem, NotFound>> FinishResetAsync(
        FinishResetRequest request, AccountService accounts, CancellationToken cancellationToken) =>
        await accounts.FinishResetAsync(request.Token, request.NewPassword, cancellationToken) switch
        {
            null => TypedResults.NotFound(),
            { Count: 0 } => TypedResults.NoContent(),
            var problems => Problem("newPassword", [.. problems]),
        };

    private static async Task<NoContent> SignOutAsync(
        IActorAccessor actors, AccountService accounts, HttpContext context, bool everywhere)
    {
        await accounts.SignOutAsync(actors.Current!, everywhere, context.RequestAborted);
        await context.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<TwoStepSecretResponse>, ValidationProblem>> BeginTwoStepsAsync(
        PasswordRequest request, IActorAccessor actors, AccountService accounts, CancellationToken cancellationToken)
    {
        var actor = actors.Current!;
        if (await accounts.BeginTwoStepsAsync(actor, request.Password, cancellationToken) is not { } secret)
        {
            return Problem("password", "The password is wrong, or two-step sign-in is already on.");
        }

        var email = Uri.EscapeDataString((await accounts.DescribeAsync(actor)).Email);
        return TypedResults.Ok(new TwoStepSecretResponse(
            secret, $"otpauth://totp/ZubeClaim%20AI:{email}?secret={secret}&issuer=ZubeClaim%20AI&digits=6"));
    }

    private static async Task<Results<Ok<RecoveryCodesResponse>, ValidationProblem>> FinishTwoStepsAsync(
        CodeRequest request, IActorAccessor actors, AccountService accounts, HttpContext context,
        CancellationToken cancellationToken)
    {
        if (await accounts.FinishTwoStepsAsync(actors.Current!, request.Code, cancellationToken) is not var (session, codes))
        {
            return Problem("code", "The code is not right. Wait for a new one and try again.");
        }

        await SessionCookie.SignInAsync(context, session);
        return TypedResults.Ok(new RecoveryCodesResponse(codes));
    }

    private static async Task<Results<NoContent, ValidationProblem>> ChangePasswordAsync(
        ChangePasswordRequest request, IActorAccessor actors, AccountService accounts, HttpContext context,
        CancellationToken cancellationToken)
    {
        if (await accounts.ChangePasswordAsync(actors.Current!, request.CurrentPassword, request.NewPassword, cancellationToken)
            is not var (session, problems))
        {
            return Problem("currentPassword", "The current password is wrong.");
        }

        if (session is null)
        {
            return Problem("newPassword", [.. problems]);
        }

        await SessionCookie.SignInAsync(context, session);
        return TypedResults.NoContent();
    }

    private static async Task<Ok<MeResponse>> MeAsync(IActorAccessor actors, AccountService accounts,
        IOrganizationService organizations, IMemberPortal portal, CancellationToken cancellationToken)
    {
        var actor = actors.Current!;
        var account = await accounts.DescribeAsync(actor);
        return TypedResults.Ok(new MeResponse(account.DisplayName, account.Email, account.TwoStepsEnabled,
            actor.MustSetUpTwoSteps,
            actor.Organization is { } active ? new ActiveOrganizationResponse(active.Id, active.Type, active.Role, Duties.List(active.Duties)) : null,
            [.. (await organizations.ListOwnMembershipsAsync(actor.UserId, cancellationToken)).Select(m => new MembershipResponse(m.OrganizationId, m.OrganizationName, m.Type, m.Role))],
            await portal.IsMemberAsync(actor.UserId, cancellationToken), actor.UsedTwoSteps));
    }

    private static async Task<Results<NoContent, NotFound>> SwitchAsync(SwitchOrganizationRequest request,
        IActorAccessor actors, AccountService accounts, CancellationToken cancellationToken) =>
        await accounts.SwitchOrganizationAsync(actors.Current!, request.OrganizationId, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();

    private static ValidationProblem Problem(string field, params string[] messages) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = messages });
}
