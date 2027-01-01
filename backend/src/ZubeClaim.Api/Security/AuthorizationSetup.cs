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

    /// <summary>Clinic staff with at least one duty.</summary>
    public const string ClinicDuty = nameof(ClinicDuty);

    /// <summary>Clinic staff who check cover and work on visits: the front desk and the insurance desk.</summary>
    public const string FrontDesk = nameof(FrontDesk);

    /// <summary>Clinic staff who see medical reasons and documents.</summary>
    public const string InsuranceDesk = nameof(InsuranceDesk);

    /// <summary>Clinic staff who see amounts and decisions: billing and the insurance desk.</summary>
    public const string ClaimMoney = nameof(ClaimMoney);

    /// <summary>The insurer's staff, or the clinic's insurance desk.</summary>
    public const string InsurerOrInsuranceDesk = nameof(InsurerOrInsuranceDesk);

    /// <summary>The insurer's staff, or clinic staff who see amounts.</summary>
    public const string InsurerOrClaimMoney = nameof(InsurerOrClaimMoney);
    /// <summary>Clinic staff who signed in with two steps, because this page shows more about a person.</summary>
    public const string BenefitOverview = nameof(BenefitOverview);

    /// <summary>The clinic's billing, signed in with two steps, because this page shows the money of the whole clinic.</summary>
    public const string ClinicMoney = nameof(ClinicMoney);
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
            .AddPolicy(Policies.ClinicDuty, Duty(ClinicDuties.All))
            .AddPolicy(Policies.FrontDesk, Duty(ClinicDuties.FrontDesk | ClinicDuties.InsuranceDesk))
            .AddPolicy(Policies.InsuranceDesk, Duty(ClinicDuties.InsuranceDesk))
            .AddPolicy(Policies.ClaimMoney, Duty(ClinicDuties.InsuranceDesk | ClinicDuties.Billing))
            .AddPolicy(Policies.InsurerOrInsuranceDesk, Duty(ClinicDuties.InsuranceDesk, orInsurer: true))
            .AddPolicy(Policies.InsurerOrClaimMoney, Duty(ClinicDuties.InsuranceDesk | ClinicDuties.Billing, orInsurer: true))
            .AddPolicy(Policies.BenefitOverview, policy => policy.RequireAuthenticatedUser().AddRequirements(
                new ActorRequirement(o => o.Duties.HasAny(ClinicDuties.FrontDesk | ClinicDuties.InsuranceDesk)), new TwoStepsRequirement()))
            .AddPolicy(Policies.ClinicMoney, policy => policy.RequireAuthenticatedUser().AddRequirements(
                new ActorRequirement(o => o.Duties.HasAny(ClinicDuties.Billing)), new TwoStepsRequirement()))
            .AddPolicy(Policies.AuditReaders, Require(role => role.IsAdministrator() || role is StaffRole.Auditor))
            .AddPolicy(Policies.QuestionAskers, Require(role => role is StaffRole.InsurerAdmin or StaffRole.ProviderAdmin or StaffRole.Auditor))
            .AddPolicy(Policies.HintReaders, Require(role => role is StaffRole.ClaimsReviewer or StaffRole.Auditor))
            .AddPolicy(Policies.OwnRecords, policy => policy.RequireAuthenticatedUser().AddRequirements(new TwoStepsRequirement()))
            .AddPolicy(Policies.InsurerOrProviderStaff, Require(role => !role.BelongsTo(OrganizationType.Platform)));

        return services;
    }

    private static Action<AuthorizationPolicyBuilder> Require(Func<StaffRole, bool> role) => policy =>
        policy.RequireAuthenticatedUser().AddRequirements(new ActorRequirement(o => role(o.Role)));

    private static Action<AuthorizationPolicyBuilder> Duty(ClinicDuties duties, bool orInsurer = false) => policy =>
        policy.RequireAuthenticatedUser().AddRequirements(new ActorRequirement(o => o.Duties.HasAny(duties) || (orInsurer && o.Type is OrganizationType.Insurer)));
}

public sealed record ActorRequirement(Func<ActiveOrganization, bool> Allows) : IAuthorizationRequirement;

public sealed class ActorRequirementHandler(IActorAccessor actors) : AuthorizationHandler<ActorRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ActorRequirement requirement)
    {
        if (actors.Current is { Organization: { } active, MustSetUpTwoSteps: false } && requirement.Allows(active))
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
