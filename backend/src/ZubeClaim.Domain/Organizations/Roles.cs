namespace ZubeClaim.Domain.Organizations;

public enum OrganizationType
{
    Platform,
    Provider,
    Insurer,
}

public enum OrganizationStatus
{
    Active,
    Suspended,
}

public enum StaffRole
{
    PlatformOperator,
    ProviderAdmin,
    ProviderClerk,
    InsurerAdmin,
    ClaimsReviewer,
    SettlementOfficer,
    Auditor,
}

/// <summary>The role rules in one place, so no screen or endpoint invents its own (docs/03).</summary>
public static class RoleRules
{
    public static bool BelongsTo(this StaffRole role, OrganizationType type) => role switch
    {
        StaffRole.PlatformOperator => type is OrganizationType.Platform,
        StaffRole.ProviderAdmin or StaffRole.ProviderClerk => type is OrganizationType.Provider,
        StaffRole.InsurerAdmin or StaffRole.ClaimsReviewer or StaffRole.SettlementOfficer or StaffRole.Auditor
            => type is OrganizationType.Insurer,
        _ => false,
    };

    /// <summary>Everyone needs two-step sign-in, except clinic staff who work only at the front desk.</summary>
    public static bool RequiresTwoStepSignIn(this StaffRole role, ClinicDuties duties) =>
        role is not StaffRole.ProviderClerk || duties.HasAny(ClinicDuties.InsuranceDesk | ClinicDuties.Billing);

    public static bool IsAdministrator(this StaffRole role) =>
        role is StaffRole.PlatformOperator or StaffRole.ProviderAdmin or StaffRole.InsurerAdmin;

    public static StaffRole FirstAdministrator(OrganizationType type) => type switch
    {
        OrganizationType.Platform => StaffRole.PlatformOperator,
        OrganizationType.Provider => StaffRole.ProviderAdmin,
        OrganizationType.Insurer => StaffRole.InsurerAdmin,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };
}
