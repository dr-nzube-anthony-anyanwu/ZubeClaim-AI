using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Organizations;
using ZubeClaim.Application.Portals;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Portals;

public sealed class PlatformService(ActorTransaction transactions, AuditTrail audit, IInvitationDelivery delivery, TimeProvider clock) : IPlatformService
{
    private sealed record OrganizationRow(Guid Id, string Name, string Type, string Status, DateTimeOffset CreatedAt, long Staff, long Claims);
    private sealed record Administrator(Guid UserId, string Email);

    public Task<PlatformView> GetAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, _) =>
        {
            var organizations = await database.Database.SqlQuery<OrganizationRow>($"""
                SELECT id AS "Id", name AS "Name", type AS "Type", status AS "Status", created_at AS "CreatedAt", staff AS "Staff", claims AS "Claims"
                FROM app.platform_organizations() ORDER BY created_at DESC LIMIT 500
                """).ToListAsync(cancellationToken);
            var health = await database.Database.SqlQuery<PlatformHealthView>($"""
                SELECT sign_ins AS "SignInsToday", refused AS "RefusedSignInsToday", resets AS "ResetsThisWeek",
                  unanswered AS "PaymentsWithoutAnswer", unscanned AS "DocumentsWaiting",
                  m.calls AS "ModelCallsToday", m.calls_per_day AS "ModelCallsPerDay", m.usd_total AS "ModelUsdTotal", m.usd_in_total AS "ModelUsdLimit"
                FROM app.platform_health() CROSS JOIN app.model_usage() m
                """).SingleAsync(cancellationToken);
            return new PlatformView([.. organizations.OrderBy(o => o.Name, StringComparer.Ordinal).Select(o => new PlatformOrganizationView(
                o.Id, o.Name, Enum.Parse<OrganizationType>(o.Type), Enum.Parse<OrganizationStatus>(o.Status), o.CreatedAt, o.Staff, o.Claims))], health);
        }, cancellationToken);

    public Task<bool> SetStatusAsync(Actor actor, Guid organizationId, OrganizationStatus status, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, platform) =>
        {
            var organization = await database.Organizations.SingleOrDefaultAsync(o => o.Id == organizationId, cancellationToken);
            if (organization is null)
            {
                return false;
            }

            var before = organization.Status;
            organization.SetStatus(status);
            audit.Add("organization.status_changed", actor.UserId, platform, organizationId, detail: $"{before} to {status}");
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public Task<bool> ResetOnlyAdministratorAsync(Actor actor, Guid organizationId, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, platform) =>
        {
            var person = await database.Database.SqlQuery<Administrator>(
                $"SELECT user_id AS \"UserId\", email AS \"Email\" FROM app.only_administrator({organizationId})").SingleOrDefaultAsync(cancellationToken);
            if (person is null)
            {
                return false;
            }

            var (token, hash) = InvitationTokens.Create();
            var reset = SignInReset.Create(organizationId, person.UserId, hash, actor.UserId, clock.GetUtcNow());
            database.SignInResets.Add(reset);
            audit.Add("organization.administrator_reset_started", actor.UserId, platform, organizationId);
            await database.SaveChangesAsync(cancellationToken);
            await delivery.DeliverResetAsync(reset.Id, person.Email, token, cancellationToken);
            return true;
        }, cancellationToken);

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Guid, Task<T>> work, CancellationToken cancellationToken) =>
        actor is { Organization: { Role: StaffRole.PlatformOperator } active, MustSetUpTwoSteps: false }
            ? transactions.RunAsync(actor.UserId, active.Id, database => work(database, active.Id), cancellationToken)
            : throw new DomainRuleException("This is for the platform operator.");
}
