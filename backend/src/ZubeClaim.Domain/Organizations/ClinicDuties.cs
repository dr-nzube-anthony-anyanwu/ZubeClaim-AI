namespace ZubeClaim.Domain.Organizations;

/// <summary>What a person does at a clinic. One person may have several. The numbers are also used by the database (app.clinic_may), so they never change.</summary>
[Flags]
public enum ClinicDuties
{
    None = 0,

    /// <summary>Checks cover, opens visits and enters services. Sees no medical reason and no document.</summary>
    FrontDesk = 1,

    /// <summary>Asks for authorizations, prepares and sends claims, and writes down answers of outside insurers.</summary>
    InsuranceDesk = 2,

    /// <summary>Sees amounts and decisions, and accepts a partly approved amount. Sees no medical reason and no document.</summary>
    Billing = 4,
    All = FrontDesk | InsuranceDesk | Billing,
}

public static class DutyRules
{
    public static readonly IReadOnlyList<ClinicDuties> Each = [ClinicDuties.FrontDesk, ClinicDuties.InsuranceDesk, ClinicDuties.Billing];

    /// <summary>True if the person has at least one of the wanted duties.</summary>
    public static bool HasAny(this ClinicDuties mine, ClinicDuties wanted) => (mine & wanted) != 0;

    /// <summary>A new employee starts at the front desk. The first administrator must be able to work alone.</summary>
    public static ClinicDuties ToStartWith(StaffRole role) => role switch
    {
        StaffRole.ProviderAdmin => ClinicDuties.All,
        StaffRole.ProviderClerk => ClinicDuties.FrontDesk,
        _ => ClinicDuties.None,
    };

    public static ClinicDuties Require(StaffRole role, ClinicDuties duties)
    {
        if (!role.BelongsTo(OrganizationType.Provider))
        {
            return duties is ClinicDuties.None ? duties : throw new DomainRuleException("Only clinic staff have duties.");
        }

        return (duties & ~ClinicDuties.All) != 0 || (role is StaffRole.ProviderClerk && duties is ClinicDuties.None)
            ? throw new DomainRuleException("Give this person at least one duty: front desk, insurance desk or billing.")
            : duties;
    }
}
