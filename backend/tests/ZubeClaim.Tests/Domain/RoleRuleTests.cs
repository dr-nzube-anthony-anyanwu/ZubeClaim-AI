using ZubeClaim.Domain;
using ZubeClaim.Domain.Organizations;

namespace ZubeClaim.Tests.Domain;

public sealed class RoleRuleTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    [Fact]
    public void Every_role_belongs_to_exactly_one_kind_of_organization() =>
        Assert.All(Enum.GetValues<StaffRole>(), role =>
            Assert.Single(Enum.GetValues<OrganizationType>(), type => role.BelongsTo(type)));

    [Fact]
    public void Only_the_front_desk_may_skip_two_step_sign_in()
    {
        Assert.Equal([StaffRole.ProviderClerk], Enum.GetValues<StaffRole>().Where(role => !role.RequiresTwoStepSignIn(ClinicDuties.FrontDesk)));
        foreach (var duties in new[] { ClinicDuties.InsuranceDesk, ClinicDuties.Billing, ClinicDuties.All, ClinicDuties.FrontDesk | ClinicDuties.Billing })
        {
            Assert.All(Enum.GetValues<StaffRole>(), role => Assert.True(role.RequiresTwoStepSignIn(duties)));
        }
    }

    [Fact]
    public void Duties_belong_to_clinic_staff_and_a_new_employee_starts_at_the_front_desk()
    {
        Assert.Equal((ClinicDuties.FrontDesk, ClinicDuties.All, ClinicDuties.None),
            (DutyRules.ToStartWith(StaffRole.ProviderClerk), DutyRules.ToStartWith(StaffRole.ProviderAdmin), DutyRules.ToStartWith(StaffRole.ClaimsReviewer)));
        Assert.Equal(ClinicDuties.None, DutyRules.Require(StaffRole.ProviderAdmin, ClinicDuties.None)); // an administrator may do only that
        foreach (var (role, duties) in new[] { (StaffRole.ProviderClerk, ClinicDuties.None), (StaffRole.ProviderClerk, (ClinicDuties)8), (StaffRole.ClaimsReviewer, ClinicDuties.Billing) })
        {
            Assert.Throws<DomainRuleException>(() => DutyRules.Require(role, duties));
        }
    }

    [Theory]
    [InlineData(OrganizationType.Provider, StaffRole.PlatformOperator)]
    [InlineData(OrganizationType.Provider, StaffRole.InsurerAdmin)]
    [InlineData(OrganizationType.Insurer, StaffRole.ProviderAdmin)]
    [InlineData(OrganizationType.Insurer, StaffRole.PlatformOperator)]
    public void Invitation_and_membership_refuse_a_role_from_another_kind(OrganizationType type, StaffRole role)
    {
        var organization = Organization.Create(type, "ZC-Fictional", Now);
        Assert.Throws<DomainRuleException>(() => Invitation.Create(organization, "A@B.EXAMPLE", role, [1], null, Now));
        Assert.Throws<DomainRuleException>(() => StaffMembership.Create(Guid.NewGuid(), organization.Id, type, role, Now));
    }

    [Fact]
    public void Nobody_changes_their_own_role()
    {
        var me = Guid.NewGuid();
        var membership = StaffMembership.Create(me, Guid.NewGuid(), OrganizationType.Provider, StaffRole.ProviderClerk, Now);
        Assert.Throws<DomainRuleException>(() =>
            membership.Change(me, OrganizationType.Provider, StaffRole.ProviderAdmin, MembershipStatus.Active));
    }

    [Fact]
    public void Invitation_works_once_and_for_three_days()
    {
        var organization = Organization.Create(OrganizationType.Provider, "ZC-Fictional", Now);
        var invitation = Invitation.Create(organization, "A@B.EXAMPLE", StaffRole.ProviderClerk, [1], null, Now);
        Assert.False(invitation.CanBeAccepted(Now + Invitation.Lifetime));
        Assert.True(invitation.CanBeAccepted(Now + Invitation.Lifetime - TimeSpan.FromSeconds(1)));
        invitation.Accept(Now);
        Assert.Throws<DomainRuleException>(() => invitation.Accept(Now));
    }
}
