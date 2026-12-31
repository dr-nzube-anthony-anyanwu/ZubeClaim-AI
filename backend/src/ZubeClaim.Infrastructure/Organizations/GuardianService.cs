using Microsoft.EntityFrameworkCore;
using Npgsql;
using ZubeClaim.Application.Organizations;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Organizations;

/// <summary>Links a parent or guardian to a child. The database checks every rule again (guard_guardian_link).</summary>
public sealed class GuardianService(ActorTransaction transactions, AuditTrail audit, TimeProvider clock) : IGuardianService
{
    public Task<IReadOnlyList<GuardianLinkView>> ListAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<GuardianLinkView>>(actor, async (database, _) =>
        {
            var today = BusinessCalendar.Today(clock.GetUtcNow());
            var rows = await (from link in database.GuardianLinks.AsNoTracking()
                              join child in database.InsuredMembers on link.ChildId equals child.Id
                              join guardian in database.InsuredMembers on link.GuardianId equals guardian.Id
                              orderby link.EndedAt != null, child.MemberNumber, link.CreatedAt
                              select new { link, child, guardian }).Take(200).ToListAsync(cancellationToken);
            return [.. rows.Select(r =>
            {
                var adult = GuardianLink.AdultFrom(r.child.DateOfBirth);
                return new GuardianLinkView(r.link.Id, r.child.MemberNumber, r.child.DisplayName, r.guardian.MemberNumber, r.guardian.DisplayName, r.link.Relation,
                    r.link.Proof, r.link.CreatedAt, adult.AddDays(-1), r.link.EndedAt, r.link.EndedAt is null && today < adult);
            })];
        }, cancellationToken);

    public async Task<Guid?> LinkAsync(Actor actor, Guid childId, Guid guardianId, GuardianRelation relation, GuardianProof proof, CancellationToken cancellationToken)
    {
        try
        {
            return await RunAsync(actor, async (database, insurer) =>
            {
                var members = await database.InsuredMembers.AsNoTracking().Where(m => m.InsurerId == insurer && (m.Id == childId || m.Id == guardianId))
                    .ToDictionaryAsync(m => m.Id, cancellationToken);
                if (!members.TryGetValue(childId, out var child) || !members.TryGetValue(guardianId, out var guardian))
                {
                    return (Guid?)null;
                }

                var link = GuardianLink.Create(child, guardian, relation, proof, actor.UserId, clock.GetUtcNow());
                if (!await database.Users.AnyAsync(u => u.Id == link.GuardianUserId && u.TwoFactorEnabled, cancellationToken))
                {
                    throw new DomainRuleException("The parent or guardian must first turn on two-step sign-in.");
                }

                database.GuardianLinks.Add(link);
                audit.Add("member.guardian_linked", actor.UserId, insurer, childId); // what was checked, and by whom, stays with the link
                await database.SaveChangesAsync(cancellationToken);
                return link.Id;
            }, cancellationToken);
        }
        catch (DbUpdateException problem) when (problem.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ClaimConflictException("These two are already linked.");
        }
    }

    public Task<bool> EndAsync(Actor actor, Guid linkId, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, insurer) =>
        {
            if (await database.GuardianLinks.SingleOrDefaultAsync(l => l.Id == linkId && l.InsurerId == insurer, cancellationToken) is not { } link)
            {
                return false;
            }

            if (link.EndedAt is null)
            {
                link.End(actor.UserId, clock.GetUtcNow());
                audit.Add("member.guardian_ended", actor.UserId, insurer, link.ChildId);
                await database.SaveChangesAsync(cancellationToken);
            }

            return true;
        }, cancellationToken);

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Guid, Task<T>> work, CancellationToken cancellationToken) =>
        actor is { Organization: { Role: StaffRole.InsurerAdmin } insurer, MustSetUpTwoSteps: false }
            ? transactions.RunAsync(actor.UserId, insurer.Id, database => work(database, insurer.Id), cancellationToken)
            : throw new DomainRuleException("Only the insurer's administrator can do this.");
}
