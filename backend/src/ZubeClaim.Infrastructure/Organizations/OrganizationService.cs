using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Organizations;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Organizations;

/// <summary>
/// Checks access here and again in the database. Requests for another organization's record return null.
/// </summary>
public sealed class OrganizationService(
    ActorTransaction transactions, AuditTrail audit, IInvitationDelivery delivery,
    ILookupNormalizer normalizer, TimeProvider clock) : IOrganizationService
{
    public Task<IReadOnlyList<OrganizationView>> ListAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<OrganizationView>>(actor, async database => await database.Organizations.AsNoTracking()
            .OrderBy(o => o.DisplayName).Take(200)
            .Select(o => new OrganizationView(o.Id, o.Type, o.Status, o.DisplayName))
            .ToListAsync(cancellationToken), cancellationToken);

    public Task<OrganizationView?> GetAsync(Actor actor, Guid organizationId, CancellationToken cancellationToken) =>
        RunAsync(actor, database => database.Organizations.AsNoTracking()
            .Where(o => o.Id == organizationId)
            .Select(o => new OrganizationView(o.Id, o.Type, o.Status, o.DisplayName))
            .SingleOrDefaultAsync(cancellationToken), cancellationToken);

    public async Task<OrganizationView?> RenameAsync(
        Actor actor, Guid organizationId, string displayName, CancellationToken cancellationToken)
    {
        if (!Administers(actor, organizationId))
        {
            return null;
        }

        return await RunAsync(actor, async database =>
        {
            var organization = await database.Organizations.SingleOrDefaultAsync(o => o.Id == organizationId, cancellationToken);
            if (organization is null)
            {
                return null;
            }

            organization.Rename(displayName);
            audit.Add("organization.renamed", actor.UserId, organizationId, organizationId);
            await database.SaveChangesAsync(cancellationToken);
            return View(organization);
        }, cancellationToken);
    }

    public async Task<OrganizationView> CreateAsync(Actor actor, OrganizationType type, string displayName,
        string adminEmail, VerificationMethod verification, CancellationToken cancellationToken)
    {
        RequireOperator(actor, type);
        return await RunAsync(actor, database => AddAsync(database, actor, type, displayName, adminEmail, verification, cancellationToken), cancellationToken);
    }

    /// <summary>Part of a transaction that is already open: the organization, its activity entry and the first invitation.</summary>
    internal async Task<OrganizationView> AddAsync(ZubeClaimDbContext database, Actor actor, OrganizationType type, string displayName,
        string adminEmail, VerificationMethod verification, CancellationToken cancellationToken)
    {
        RequireOperator(actor, type);
        if (!Enum.IsDefined(verification))
        {
            throw new DomainRuleException("Say how you checked this organization.");
        }

        var organization = Organization.Create(type, displayName, clock.GetUtcNow());
        database.Organizations.Add(organization);
        audit.Add("organization.created", actor.UserId, actor.Organization!.Id, organization.Id, detail: verification.ToString());
        await database.SaveChangesAsync(cancellationToken);
        await AddInvitationAsync(database, actor, organization, adminEmail, RoleRules.FirstAdministrator(type), cancellationToken);
        return View(organization);
    }

    public async Task<bool> InviteFirstAdministratorAsync(Actor actor, Guid organizationId, string email, CancellationToken cancellationToken)
    {
        RequireOperator(actor, OrganizationType.Provider);
        return await RunAsync(actor, async database =>
        {
            var organization = await database.Organizations.SingleOrDefaultAsync(o => o.Id == organizationId, cancellationToken);
            if (organization is null || organization.Type is OrganizationType.Platform)
            {
                return false;
            }

            var role = RoleRules.FirstAdministrator(organization.Type);
            if (!await database.Database.SqlQuery<bool>($"SELECT app.awaits_first_administrator({organizationId}, {role.ToString()}) AS \"Value\"").SingleAsync(cancellationToken))
            {
                throw new DomainRuleException("This works only for an active organization where nobody has joined yet.");
            }

            await database.Database.ExecuteSqlAsync($"SELECT app.end_first_invitations({organizationId})", cancellationToken);
            await AddInvitationAsync(database, actor, organization, email, role, cancellationToken);
            return true;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<StaffView>?> ListStaffAsync(Actor actor, Guid organizationId, CancellationToken cancellationToken)
    {
        if (!Administers(actor, organizationId))
        {
            return Task.FromResult<IReadOnlyList<StaffView>?>(null);
        }

        return RunAsync<IReadOnlyList<StaffView>?>(actor, async database => await (
            from membership in database.StaffMemberships.AsNoTracking()
            join user in database.Users on membership.UserId equals user.Id
            where membership.OrganizationId == organizationId
            orderby user.DisplayName
            select new StaffView(membership.Id, user.DisplayName, user.Email!, membership.Role, membership.Status, membership.Duties))
            .Take(500).ToListAsync(cancellationToken), cancellationToken);
    }

    public async Task<bool> ChangeStaffAsync(Actor actor, Guid organizationId, Guid membershipId, StaffRole role,
        MembershipStatus status, ClinicDuties? duties, CancellationToken cancellationToken)
    {
        if (!Administers(actor, organizationId))
        {
            return false;
        }

        return await RunAsync(actor, async database =>
        {
            var membership = await database.StaffMemberships.SingleOrDefaultAsync(
                m => m.Id == membershipId && m.OrganizationId == organizationId, cancellationToken);
            if (membership is null)
            {
                return false;
            }

            var before = membership.Duties;
            membership.Change(actor.UserId, actor.Organization!.Type, role, status, duties);
            await RequireSomebodyAtInsuranceDeskAsync(database, organizationId, membership.UserId, before, membership.Duties, cancellationToken);
            audit.Add(membership.Duties == before ? "staff.changed" : "staff.duties_changed", actor.UserId, organizationId, membershipId);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);
    }

    public async Task<InvitationView?> InviteAsync(
        Actor actor, Guid organizationId, string email, StaffRole role, ClinicDuties? duties, CancellationToken cancellationToken)
    {
        if (!Administers(actor, organizationId))
        {
            return null;
        }

        return await RunAsync(actor, async database =>
        {
            var organization = await database.Organizations.AsNoTracking()
                .SingleOrDefaultAsync(o => o.Id == organizationId, cancellationToken);
            return organization is null
                ? null
                : await AddInvitationAsync(database, actor, organization, email, role, cancellationToken, duties);
        }, cancellationToken);
    }

    public Task SetOwnDutiesAsync(Actor actor, ClinicDuties duties, CancellationToken cancellationToken)
    {
        if (actor is not { Organization: { Role: StaffRole.ProviderAdmin } clinic, MustSetUpTwoSteps: false })
        {
            throw new DomainRuleException("Only the clinic's administrator can do this.");
        }

        _ = DutyRules.Require(clinic.Role, duties);
        return RunAsync(actor, async database =>
        {
            await RequireSomebodyAtInsuranceDeskAsync(database, clinic.Id, actor.UserId, clinic.Duties, duties, cancellationToken);
            await database.Database.ExecuteSqlAsync($"SELECT app.set_my_duties({(int)duties})", cancellationToken);
            audit.Add("staff.own_duties_changed", actor.UserId, clinic.Id, actor.UserId);
            return await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    /// <summary>The database refuses this too; here the person gets a clear reason.</summary>
    private static async Task RequireSomebodyAtInsuranceDeskAsync(ZubeClaimDbContext database, Guid clinic, Guid person, ClinicDuties before, ClinicDuties after, CancellationToken cancellationToken)
    {
        if (before.HasAny(ClinicDuties.InsuranceDesk) && !after.HasAny(ClinicDuties.InsuranceDesk)
            && !(await database.StaffMemberships.AsNoTracking().Where(m => m.OrganizationId == clinic && m.UserId != person && m.Status == MembershipStatus.Active)
                .Select(m => m.Duties).ToListAsync(cancellationToken)).Any(d => d.HasAny(ClinicDuties.InsuranceDesk)))
        {
            throw new DomainRuleException("Nobody else has the insurance desk. First give this duty to somebody, or nobody could send claims.");
        }
    }

    public async Task<ResetOutcome> StartSignInResetAsync(
        Actor actor, Guid organizationId, Guid membershipId, CancellationToken cancellationToken)
    {
        if (!Administers(actor, organizationId))
        {
            return ResetOutcome.NotFound;
        }

        return await RunAsync(actor, async database =>
        {
            var person = await (
                from membership in database.StaffMemberships.AsNoTracking()
                join user in database.Users on membership.UserId equals user.Id
                where membership.Id == membershipId && membership.OrganizationId == organizationId
                    && membership.Status == MembershipStatus.Active && user.Id != actor.UserId
                select new { user.Id, user.Email }).SingleOrDefaultAsync(cancellationToken);
            if (person is null)
            {
                return ResetOutcome.NotFound;
            }

            var allowed = await database.Database
                .SqlQuery<bool>($"SELECT app.can_reset_sign_in({person.Id}, {organizationId}) AS \"Value\"").SingleAsync(cancellationToken);
            if (!allowed)
            {
                return ResetOutcome.NotAllowed;
            }

            var (token, hash) = InvitationTokens.Create();
            var reset = SignInReset.Create(organizationId, person.Id, hash, actor.UserId, clock.GetUtcNow());
            database.SignInResets.Add(reset);
            audit.Add("staff.sign_in_reset_started", actor.UserId, organizationId, membershipId);
            await database.SaveChangesAsync(cancellationToken);
            await delivery.DeliverResetAsync(reset.Id, person.Email!, token, cancellationToken);
            return ResetOutcome.Sent;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<InsuredMemberView>> ListInsuredMembersAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<InsuredMemberView>>(actor, async database => await database.InsuredMembers.AsNoTracking()
            .OrderBy(m => m.MemberNumber).Take(200)
            .Select(m => new InsuredMemberView(m.Id, m.MemberNumber, m.DisplayName, m.UserId != null))
            .ToListAsync(cancellationToken), cancellationToken);

    public Task<InsuredMemberView?> GetInsuredMemberAsync(Actor actor, Guid memberId, CancellationToken cancellationToken) =>
        RunAsync(actor, database => database.InsuredMembers.AsNoTracking()
            .Where(m => m.Id == memberId)
            .Select(m => new InsuredMemberView(m.Id, m.MemberNumber, m.DisplayName, m.UserId != null))
            .SingleOrDefaultAsync(cancellationToken), cancellationToken);

    public async Task<bool> InviteMemberAsync(Actor actor, Guid memberId, string email, CancellationToken cancellationToken)
    {
        RequireInsurerAdministrator(actor);
        return await RunAsync(actor, async database =>
        {
            var member = await database.InsuredMembers.AsNoTracking().SingleOrDefaultAsync(m => m.Id == memberId, cancellationToken);
            if (member is null)
            {
                return false;
            }

            var (token, hash) = InvitationTokens.Create();
            var invitation = MemberInvitation.Create(member, normalizer.NormalizeEmail(email.Trim()), hash, actor.UserId, clock.GetUtcNow());
            database.MemberInvitations.Add(invitation);
            audit.Add("member.invited", actor.UserId, actor.Organization!.Id, memberId);
            await database.SaveChangesAsync(cancellationToken);
            await delivery.DeliverAsync(invitation.Id, email.Trim(), "ZubeClaim AI as an insured member", token, cancellationToken);
            return true;
        }, cancellationToken);
    }

    public async Task<bool> RemoveMemberAccountAsync(Actor actor, Guid memberId, CancellationToken cancellationToken)
    {
        RequireInsurerAdministrator(actor);
        return await RunAsync(actor, async database =>
        {
            var member = await database.InsuredMembers.SingleOrDefaultAsync(m => m.Id == memberId, cancellationToken);
            if (member is null)
            {
                return false;
            }

            member.RemoveAccount();
            audit.Add("member.account_removed", actor.UserId, actor.Organization!.Id, memberId);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<MembershipView>> ListOwnMembershipsAsync(Guid userId, CancellationToken cancellationToken) =>
        transactions.RunAsync<IReadOnlyList<MembershipView>>(userId, null, async database => await (
            from membership in database.StaffMemberships.AsNoTracking()
            join organization in database.Organizations on membership.OrganizationId equals organization.Id
            where membership.UserId == userId && membership.Status == MembershipStatus.Active
                && organization.Status == OrganizationStatus.Active
            orderby membership.CreatedAt
            select new MembershipView(organization.Id, organization.DisplayName, organization.Type, membership.Role, membership.Duties))
            .ToListAsync(cancellationToken), cancellationToken);

    private async Task<InvitationView> AddInvitationAsync(ZubeClaimDbContext database, Actor actor,
        Organization organization, string email, StaffRole role, CancellationToken cancellationToken, ClinicDuties? duties = null)
    {
        var (token, hash) = InvitationTokens.Create();
        var invitation = Invitation.Create(
            organization, normalizer.NormalizeEmail(email.Trim()), role, hash, actor.UserId, clock.GetUtcNow(), duties);
        database.Invitations.Add(invitation);
        audit.Add("invitation.created", actor.UserId, actor.Organization!.Id, invitation.Id);
        await database.SaveChangesAsync(cancellationToken);
        await delivery.DeliverAsync(invitation.Id, email.Trim(), organization.DisplayName, token, cancellationToken);
        return new InvitationView(invitation.Id, email.Trim(), role, invitation.ExpiresAt);
    }

    private static void RequireOperator(Actor actor, OrganizationType type)
    {
        if (type is OrganizationType.Platform || actor is not { Organization.Role: StaffRole.PlatformOperator, MustSetUpTwoSteps: false })
        {
            throw new DomainRuleException("Only the platform operator can add providers and insurers.");
        }
    }

    private static void RequireInsurerAdministrator(Actor actor)
    {
        if (actor is not { Organization.Role: StaffRole.InsurerAdmin, MustSetUpTwoSteps: false })
        {
            throw new DomainRuleException("Only the insurer's administrator can do this.");
        }
    }

    private static bool Administers(Actor actor, Guid organizationId) =>
        actor.Organization is { } active && active.Id == organizationId && active.Role.IsAdministrator() && !actor.MustSetUpTwoSteps;

    private static OrganizationView View(Organization o) => new(o.Id, o.Type, o.Status, o.DisplayName);

    // Until two-step sign-in is set up, a privileged role gives no organization access at all.
    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Task<T>> work, CancellationToken cancellationToken) =>
        transactions.RunAsync(actor.UserId, actor.MustSetUpTwoSteps ? null : actor.Organization?.Id, work, cancellationToken);
}
