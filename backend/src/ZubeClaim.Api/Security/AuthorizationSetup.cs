using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Api.Security;

public static class Policies
{
    /// <summary>Works in an organization and has completed two-step sign-in if the role needs it.</summary>
    public const string Staff = nameof(Staff);
    public const string OrganizationAdministrator = nameof(OrganizationAdministrator);
    public const string PlatformOperator = nameof(PlatformOperator);
    public const string InsurerStaff = nameof(InsurerStaff);
    public const string InsurerAdministrator = nameof(InsurerAdministrator);
    public const string ProviderStaff = nameof(ProviderStaff);
    /// <summary>Clinic staff who signed in with two steps, because this page shows more about a person.</summary>
    public const string BenefitOverview = nameof(BenefitOverview);
    public const string ClaimsReviewer = nameof(ClaimsReviewer);
    public const string SettlementOfficer = nameof(SettlementOfficer);
    public const string FinanceReaders = nameof(FinanceReaders);
    public const string InsurerOrProviderStaff = nameof(InsurerOrProviderStaff);
    public const string AuditReaders = nameof(AuditReaders);
    public const string HintReaders = nameof(HintReaders);
    public const string QuestionAskers = nameof(QuestionAskers);
    /// <summary>Signed in with two steps. What the person sees then depends only on their own insurance records.</summary>
    public const string OwnRecords = nameof(OwnRecords);
}

public static class AuthorizationSetup
{
    /// <summary>
    /// Default deny (ADR-011). The fallback policy covers every endpoint that has no security setting,
    /// so forgetting an attribute closes an endpoint instead of exposing it.
    /// </summary>
    public static IServiceCollection AddDefaultDenyAuthorization(this IServiceCollection services)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, SessionCookie.Configure);

        services.AddScoped<IActorAccessor, ActorAccessor>();
        services.AddScoped<IAuthorizationHandler, ActorRequirementHandler>();
        services.AddScoped<IAuthorizationHandler, TwoStepsRequirementHandler>();
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.Staff, Require(_ => true))
            .AddPolicy(Policies.OrganizationAdministrator, Require(role => role.IsAdministrator()))
            .AddPolicy(Policies.PlatformOperator, Require(role => role is StaffRole.PlatformOperator))
            .AddPolicy(Policies.InsurerStaff, Require(role => role.BelongsTo(OrganizationType.Insurer)))
            .AddPolicy(Policies.InsurerAdministrator, Require(role => role is StaffRole.InsurerAdmin))
            .AddPolicy(Policies.SettlementOfficer, Require(role => role is StaffRole.SettlementOfficer))
            .AddPolicy(Policies.FinanceReaders, Require(role => role is StaffRole.SettlementOfficer or StaffRole.InsurerAdmin or StaffRole.Auditor))
            .AddPolicy(Policies.ClaimsReviewer, Require(role => role is StaffRole.ClaimsReviewer))
            .AddPolicy(Policies.ProviderStaff, Require(role => role.BelongsTo(OrganizationType.Provider)))
            .AddPolicy(Policies.BenefitOverview, policy => policy.RequireAuthenticatedUser().AddRequirements(
                new ActorRequirement(role => role.BelongsTo(OrganizationType.Provider)), new TwoStepsRequirement()))
            .AddPolicy(Policies.AuditReaders, Require(role => role.IsAdministrator() || role is StaffRole.Auditor))
            .AddPolicy(Policies.QuestionAskers, Require(role => role is StaffRole.InsurerAdmin or StaffRole.ProviderAdmin or StaffRole.Auditor))
            .AddPolicy(Policies.HintReaders, Require(role => role is StaffRole.ClaimsReviewer or StaffRole.Auditor))
            .AddPolicy(Policies.OwnRecords, policy => policy.RequireAuthenticatedUser().AddRequirements(new TwoStepsRequirement()))
            .AddPolicy(Policies.InsurerOrProviderStaff, Require(role => !role.BelongsTo(OrganizationType.Platform)));

        return services;
    }

    private static Action<AuthorizationPolicyBuilder> Require(Func<StaffRole, bool> role) => policy =>
        policy.RequireAuthenticatedUser().AddRequirements(new ActorRequirement(role));
}

public sealed record ActorRequirement(Func<StaffRole, bool> Role) : IAuthorizationRequirement;

public sealed class ActorRequirementHandler(IActorAccessor actors) : AuthorizationHandler<ActorRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ActorRequirement requirement)
    {
        if (actors.Current is { Organization: { } active, MustSetUpTwoSteps: false } && requirement.Role(active.Role))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

public sealed record TwoStepsRequirement : IAuthorizationRequirement;

public sealed class TwoStepsRequirementHandler(IActorAccessor actors) : AuthorizationHandler<TwoStepsRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, TwoStepsRequirement requirement)
    {
        if (actors.Current is { UsedTwoSteps: true })
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
