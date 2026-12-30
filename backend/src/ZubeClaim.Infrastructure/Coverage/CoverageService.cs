using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Coverage;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Coverage;

/// <summary>
/// An insurer's plans, contracts and enrollment. The database repeats every ownership check, refuses overlapping
/// dates and refuses any change to a published version.
/// </summary>
public sealed class CoverageService(ActorTransaction transactions, AuditTrail audit, TimeProvider clock) : ICoverageService
{
    public Task<IReadOnlyList<PlanView>> ListPlansAsync(Actor actor, CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<PlanView>>(actor, async (database, _) =>
        {
            var plans = await database.Plans.AsNoTracking().OrderBy(p => p.Name).Take(100).ToListAsync(cancellationToken);
            var planIds = plans.Select(p => p.Id).ToList();
            var versions = await database.PlanVersions.AsNoTracking()
                .Where(v => planIds.Contains(v.PlanId)).OrderByDescending(v => v.Number).ToListAsync(cancellationToken);
            var versionIds = versions.Select(v => v.Id).ToList();
            var services = (await database.PlanServices.AsNoTracking()
                .Where(s => versionIds.Contains(s.PlanVersionId)).OrderBy(s => s.Code).ToListAsync(cancellationToken))
                .ToLookup(s => s.PlanVersionId);
            var benefits = (await database.PlanBenefits.AsNoTracking()
                .Where(b => versionIds.Contains(b.PlanVersionId)).OrderBy(b => b.Code).ToListAsync(cancellationToken)).ToLookup(b => b.PlanVersionId);
            return [.. plans.Select(plan => new PlanView(plan.Id, plan.Name,
                [.. versions.Where(v => v.PlanId == plan.Id).Select(v => new PlanVersionView(
                    v.Id, v.Number, v.Status, v.StartsOn, v.EndsOn, v.AnnualLimit,
                    [.. services[v.Id].Select(s => new PlanServiceView(
                        s.Id, s.Code, s.Description, s.IsCovered, s.Price, s.MemberPercent, s.WaitingDays, s.MemberFixed, s.Category, s.BenefitId, s.NeedsAuthorization, s.Part, s.AsksEye))],
                    [.. benefits[v.Id].Select(b => new PlanBenefitView(b.Id, b.Code, b.Name, b.AmountLimit, b.Times, b.EveryMonths, b.Exclusions,
                        b.Counting, b.MoneyMonths, b.LargerId, b.IsLarger, b.CountsFrom, b.Continues))]))]))];
        }, cancellationToken);

    public Task<Guid> CreatePlanAsync(Actor actor, string name, CancellationToken cancellationToken) =>
        WriteAsync(actor, "plan.created", async (database, insurer) =>
        {
            var plan = InsurancePlan.Create(insurer, name, clock.GetUtcNow());
            database.Plans.Add(plan);
            await database.SaveChangesAsync(cancellationToken);
            return plan.Id;
        }, id => id, cancellationToken);

    public Task<Guid?> AddVersionAsync(Actor actor, Guid planId, DateOnly startsOn, DateOnly endsOn, decimal annualLimit,
        CancellationToken cancellationToken) =>
        WriteAsync(actor, "plan.version_added", async (database, insurer) =>
        {
            var plan = await database.Plans.SingleOrDefaultAsync(p => p.Id == planId && p.InsurerId == insurer, cancellationToken);
            if (plan is null)
            {
                return (Guid?)null;
            }

            var last = await database.PlanVersions.Where(v => v.PlanId == planId).MaxAsync(v => (int?)v.Number, cancellationToken) ?? 0;
            var version = PlanVersion.Draft(plan, last + 1, startsOn, endsOn, annualLimit, clock.GetUtcNow());
            database.PlanVersions.Add(version);
            await database.SaveChangesAsync(cancellationToken);
            return version.Id;
        }, id => id, cancellationToken);

    public Task<Guid?> AddServiceAsync(Actor actor, Guid versionId, NewPlanService service, CancellationToken cancellationToken) =>
        WriteAsync(actor, "plan.service_added", async (database, insurer) =>
        {
            if (await FindVersionAsync(database, insurer, versionId, cancellationToken) is not { } version)
            {
                return (Guid?)null;
            }

            var benefit = service.BenefitId is { } wanted
                ? await database.PlanBenefits.AsNoTracking().SingleOrDefaultAsync(b => b.Id == wanted && b.PlanVersionId == versionId, cancellationToken)
                    ?? throw new DomainRuleException("This benefit does not belong to this plan version.")
                : null;
            var added = PlanService.Create(version, service.Code, service.Description, service.IsCovered, service.Price, service.MemberPercent,
                service.WaitingDays, clock.GetUtcNow(), service.MemberFixed, service.Category, benefit, service.NeedsAuthorization, service.Part, service.AsksEye);
            database.PlanServices.Add(added);
            await database.SaveChangesAsync(cancellationToken);
            return added.Id;
        }, id => id, cancellationToken);

    public Task<bool> RemoveServiceAsync(Actor actor, Guid versionId, Guid serviceId, CancellationToken cancellationToken) =>
        WriteAsync(actor, "plan.service_removed", async (database, insurer) =>
        {
            if (await FindVersionAsync(database, insurer, versionId, cancellationToken) is not { } version ||
                await database.PlanServices.SingleOrDefaultAsync(
                    s => s.Id == serviceId && s.PlanVersionId == versionId, cancellationToken) is not { } service)
            {
                return false;
            }

            version.RequireDraft();
            database.PlanServices.Remove(service);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, done => done ? serviceId : null, cancellationToken);

    public Task<Guid?> AddBenefitAsync(Actor actor, Guid versionId, NewPlanBenefit benefit, CancellationToken cancellationToken) =>
        WriteAsync(actor, "plan.benefit_added", async (database, insurer) =>
        {
            if (await FindVersionAsync(database, insurer, versionId, cancellationToken) is not { } version)
            {
                return (Guid?)null;
            }

            var larger = benefit.LargerId is { } wanted
                ? await database.PlanBenefits.AsNoTracking().SingleOrDefaultAsync(b => b.Id == wanted && b.PlanVersionId == versionId, cancellationToken)
                    ?? throw new DomainRuleException("This larger limit does not belong to this plan version.")
                : null;
            // Continuing is a claim about the past, so the past must show it.
            var earlier = await EarlierAsync(database, version, cancellationToken);
            foreach (var code in benefit.Continues.Concat(benefit.ContinuesEarlierUse ? [benefit.Code] : []))
            {
                var clean = ServiceCode.Require(code);
                if (!earlier.Benefits.Any(b => b.Counts(clean)))
                {
                    throw new DomainRuleException($"The last published version has no benefit with the code {clean}, so there is nothing to continue.");
                }
            }

            // A continued benefit brings along what it continued itself.
            var before = benefit.Continues.Select(ServiceCode.Require).Append(ServiceCode.Require(benefit.Code)).ToList();
            var added = PlanBenefit.Create(version, benefit.Code, benefit.Name, benefit.AmountLimit, benefit.Times, benefit.EveryMonths, benefit.Exclusions, clock.GetUtcNow(),
                new BenefitRules(benefit.Counting, benefit.MoneyMonths, larger, benefit.IsLarger, benefit.ContinuesEarlierUse,
                    [.. benefit.Continues, .. earlier.Benefits.Where(b => before.Contains(b.Code)).SelectMany(b => b.Continues)]));
            database.PlanBenefits.Add(added);
            await database.SaveChangesAsync(cancellationToken);
            return added.Id;
        }, id => id, cancellationToken);

    public Task<bool> RemoveBenefitAsync(Actor actor, Guid versionId, Guid benefitId, CancellationToken cancellationToken) =>
        WriteAsync(actor, "plan.benefit_removed", async (database, insurer) =>
        {
            if (await FindVersionAsync(database, insurer, versionId, cancellationToken) is not { } version ||
                await database.PlanBenefits.SingleOrDefaultAsync(b => b.Id == benefitId && b.PlanVersionId == versionId, cancellationToken) is not { } benefit)
            {
                return false;
            }

            version.RequireDraft();
            if (await database.PlanBenefits.AnyAsync(b => b.LargerId == benefitId, cancellationToken))
            {
                throw new DomainRuleException("Remove the benefits below this larger limit first.");
            }

            if (await database.PlanServices.AnyAsync(s => s.BenefitId == benefitId, cancellationToken))
            {
                throw new DomainRuleException("Remove the services of this benefit first.");
            }

            database.PlanBenefits.Remove(benefit);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, done => done ? benefitId : null, cancellationToken);

    public Task<bool> CopyVersionAsync(Actor actor, Guid versionId, Guid fromVersionId, CancellationToken cancellationToken) =>
        WriteAsync(actor, "plan.version_copied", async (database, insurer) =>
        {
            if (await FindVersionAsync(database, insurer, versionId, cancellationToken) is not { } version ||
                await FindVersionAsync(database, insurer, fromVersionId, cancellationToken) is null)
            {
                return false;
            }

            version.RequireDraft();
            if (await database.PlanServices.AnyAsync(s => s.PlanVersionId == versionId, cancellationToken)
                || await database.PlanBenefits.AnyAsync(b => b.PlanVersionId == versionId, cancellationToken))
            {
                throw new DomainRuleException("Copy into an empty draft. This one already has services or benefits.");
            }

            var now = clock.GetUtcNow();
            var from = await database.PlanBenefits.AsNoTracking().Where(b => b.PlanVersionId == fromVersionId).ToListAsync(cancellationToken);
            var benefits = new Dictionary<Guid, PlanBenefit>();
            foreach (var old in from.OrderByDescending(b => b.IsLarger)) // a larger limit first, so the others can stand below it
            {
                benefits.Add(old.Id, old.CopyTo(version, old.LargerId is { } above ? benefits[above] : null, now));
            }

            var services = await database.PlanServices.AsNoTracking().Where(s => s.PlanVersionId == fromVersionId).ToListAsync(cancellationToken);
            database.PlanBenefits.AddRange(benefits.Values.Where(b => b.IsLarger));
            await database.SaveChangesAsync(cancellationToken);
            database.PlanBenefits.AddRange(benefits.Values.Where(b => !b.IsLarger));
            await database.SaveChangesAsync(cancellationToken);
            database.PlanServices.AddRange(services.Select(s => PlanService.Create(version, s.Code, s.Description, s.IsCovered, s.Price, s.MemberPercent,
                s.WaitingDays, now, s.MemberFixed, s.Category, s.BenefitId is { } old ? benefits[old] : null, s.NeedsAuthorization, s.Part, s.AsksEye)));
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, done => done ? versionId : null, cancellationToken);

    public Task<IReadOnlyList<string>?> ListForgottenAsync(Actor actor, Guid versionId, CancellationToken cancellationToken) =>
        ReadAsync(actor, async (database, insurer) => await FindVersionAsync(database, insurer, versionId, cancellationToken) is { } version
            ? await ForgottenAsync(database, version, cancellationToken)
            : null, cancellationToken);

    private static async Task<IReadOnlyList<string>> ForgottenAsync(ZubeClaimDbContext database, PlanVersion version, CancellationToken cancellationToken)
    {
        var (benefits, services) = await EarlierAsync(database, version, cancellationToken);
        return RenewalCheck.Forgotten(benefits, services,
            await database.PlanBenefits.AsNoTracking().Where(b => b.PlanVersionId == version.Id).ToListAsync(cancellationToken),
            await database.PlanServices.AsNoTracking().Where(s => s.PlanVersionId == version.Id).ToListAsync(cancellationToken));
    }

    /// <summary>The published version of the same plan that ended last before this one begins.</summary>
    private static async Task<(IReadOnlyList<PlanBenefit> Benefits, IReadOnlyList<PlanService> Services)> EarlierAsync(
        ZubeClaimDbContext database, PlanVersion version, CancellationToken cancellationToken)
    {
        var last = await database.PlanVersions.AsNoTracking().Where(v => v.PlanId == version.PlanId && v.Status == PlanVersionStatus.Published && v.StartsOn < version.StartsOn)
            .OrderByDescending(v => v.StartsOn).Select(v => (Guid?)v.Id).FirstOrDefaultAsync(cancellationToken);
        return last is null ? ([], []) : (
            await database.PlanBenefits.AsNoTracking().Where(b => b.PlanVersionId == last).ToListAsync(cancellationToken),
            await database.PlanServices.AsNoTracking().Where(s => s.PlanVersionId == last).ToListAsync(cancellationToken));
    }

    public Task<bool> PublishAsync(Actor actor, Guid versionId, bool acceptRestarts, CancellationToken cancellationToken) =>
        WriteAsync(actor, "plan.version_published", async (database, insurer) =>
        {
            if (await FindVersionAsync(database, insurer, versionId, cancellationToken) is not { } version)
            {
                return false;
            }

            var forgotten = await ForgottenAsync(database, version, cancellationToken);
            if (forgotten.Count > 0)
            {
                if (!acceptRestarts)
                {
                    throw new DomainRuleException("Some limits would start again: " + string.Join(" ", forgotten) + " Continue the earlier benefits, or accept this on purpose.");
                }

                audit.Add("plan.restart_accepted", actor.UserId, insurer, versionId);
            }

            var empty = await database.PlanBenefits.CountAsync(b => b.PlanVersionId == versionId
                && !database.PlanServices.Any(s => s.BenefitId == b.Id) && !database.PlanBenefits.Any(below => below.LargerId == b.Id), cancellationToken);
            version.Publish(await database.PlanServices.CountAsync(s => s.PlanVersionId == versionId, cancellationToken), clock.GetUtcNow(), empty);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, done => done ? versionId : null, cancellationToken);

    public Task<IReadOnlyList<PartnerView>> ListProvidersAsync(Actor actor, CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<PartnerView>>(actor, async (database, _) => await database.Database
            .SqlQuery<PartnerView>($"SELECT id AS \"Id\", name AS \"Name\" FROM app.provider_directory()")
            .OrderBy(p => p.Name).Take(500).ToListAsync(cancellationToken), cancellationToken);

    public Task<IReadOnlyList<ContractView>> ListContractsAsync(Actor actor, CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<ContractView>>(actor, async (database, _) =>
        {
            var names = await PartnerNames(database).ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);
            var contracts = await database.Contracts.AsNoTracking()
                .OrderByDescending(c => c.StartsOn).Take(500).ToListAsync(cancellationToken);
            return [.. contracts.Select(c =>
            {
                var partner = c.InsurerId == actor.Organization!.Id ? c.ProviderId : c.InsurerId;
                return new ContractView(c.Id, partner, names[partner], c.StartsOn, c.EndsOn);
            })];
        }, cancellationToken, OrganizationType.Insurer, OrganizationType.Provider);

    public Task<Guid?> CreateContractAsync(Actor actor, Guid providerId, DateOnly startsOn, DateOnly? endsOn,
        CancellationToken cancellationToken) =>
        WriteAsync(actor, "contract.created", async (database, insurer) =>
        {
            var known = await database.Database
                .SqlQuery<bool>($"SELECT app.is_active_provider({providerId}) AS \"Value\"").SingleAsync(cancellationToken);
            if (!known)
            {
                return (Guid?)null;
            }

            var contract = ProviderContract.Create(insurer, providerId, startsOn, endsOn, clock.GetUtcNow());
            database.Contracts.Add(contract);
            await database.SaveChangesAsync(cancellationToken);
            return contract.Id;
        }, id => id, cancellationToken);

    public Task<bool> EndContractAsync(Actor actor, Guid contractId, DateOnly endsOn, CancellationToken cancellationToken) =>
        WriteAsync(actor, "contract.ended", async (database, insurer) =>
        {
            var contract = await database.Contracts.SingleOrDefaultAsync(
                c => c.Id == contractId && c.InsurerId == insurer, cancellationToken);
            contract?.End(endsOn);
            await database.SaveChangesAsync(cancellationToken);
            return contract is not null;
        }, done => done ? contractId : null, cancellationToken);

    public Task<Guid> AddMemberAsync(Actor actor, string memberNumber, string displayName, DateOnly dateOfBirth,
        CancellationToken cancellationToken) =>
        WriteAsync(actor, "member.added", async (database, insurer) =>
        {
            var member = InsuredMember.Create(insurer, memberNumber, displayName, dateOfBirth, null, clock.GetUtcNow());
            database.InsuredMembers.Add(member);
            await database.SaveChangesAsync(cancellationToken);
            return member.Id;
        }, id => id, cancellationToken);

    public Task<IReadOnlyList<EnrollmentView>> ListEnrollmentsAsync(Actor actor, CancellationToken cancellationToken) =>
        ReadAsync<IReadOnlyList<EnrollmentView>>(actor, async (database, _) => await (
            from enrollment in database.Enrollments.AsNoTracking()
            join version in database.PlanVersions on enrollment.PlanVersionId equals version.Id
            join plan in database.Plans on version.PlanId equals plan.Id
            orderby enrollment.StartsOn descending
            select new EnrollmentView(enrollment.Id, enrollment.MemberId, plan.Name, version.Number, enrollment.StartsOn, enrollment.EndsOn))
            .Take(500).ToListAsync(cancellationToken), cancellationToken);

    public Task<Guid?> EnrollAsync(Actor actor, Guid memberId, Guid versionId, DateOnly startsOn, DateOnly endsOn,
        CancellationToken cancellationToken) =>
        WriteAsync(actor, "member.enrolled", async (database, insurer) =>
        {
            if (!await database.InsuredMembers.AnyAsync(m => m.Id == memberId && m.InsurerId == insurer, cancellationToken) ||
                await FindVersionAsync(database, insurer, versionId, cancellationToken) is not { } version)
            {
                return (Guid?)null;
            }

            var enrollment = Enrollment.Create(insurer, memberId, version, startsOn, endsOn, clock.GetUtcNow());
            database.Enrollments.Add(enrollment);
            await database.SaveChangesAsync(cancellationToken);
            return enrollment.Id;
        }, id => id, cancellationToken);

    public Task<bool> EndEnrollmentAsync(Actor actor, Guid enrollmentId, DateOnly endsOn, CancellationToken cancellationToken) =>
        WriteAsync(actor, "enrollment.ended", async (database, insurer) =>
        {
            var enrollment = await database.Enrollments.SingleOrDefaultAsync(
                e => e.Id == enrollmentId && e.InsurerId == insurer, cancellationToken);
            enrollment?.End(endsOn);
            await database.SaveChangesAsync(cancellationToken);
            return enrollment is not null;
        }, done => done ? enrollmentId : null, cancellationToken);

    internal static IQueryable<PartnerView> PartnerNames(ZubeClaimDbContext database) =>
        database.Database.SqlQuery<PartnerView>($"SELECT id AS \"Id\", name AS \"Name\" FROM app.contract_partners()");

    private static Task<PlanVersion?> FindVersionAsync(
        ZubeClaimDbContext database, Guid insurer, Guid versionId, CancellationToken cancellationToken) =>
        database.PlanVersions.SingleOrDefaultAsync(v => v.Id == versionId && v.InsurerId == insurer, cancellationToken);

    private Task<T> ReadAsync<T>(Actor actor, Func<ZubeClaimDbContext, Guid, Task<T>> work,
        CancellationToken cancellationToken, params OrganizationType[] allowed)
    {
        var active = actor.Organization;
        if (active is null || actor.MustSetUpTwoSteps || !(allowed.Length == 0 ? [OrganizationType.Insurer] : allowed).Contains(active.Type))
        {
            throw new DomainRuleException("This is for insurer staff.");
        }

        return transactions.RunAsync(actor.UserId, active.Id, database => work(database, active.Id), cancellationToken);
    }

    private Task<T> WriteAsync<T>(Actor actor, string action, Func<ZubeClaimDbContext, Guid, Task<T>> work,
        Func<T, Guid?> subject, CancellationToken cancellationToken) =>
        actor.Organization?.Role is not StaffRole.InsurerAdmin
            ? throw new DomainRuleException("Only the insurer's administrator can do this.")
            : ReadAsync(actor, async (database, insurer) =>
            {
                var result = await work(database, insurer);
                if (subject(result) is { } changed)
                {
                    audit.Add(action, actor.UserId, insurer, changed);
                    await database.SaveChangesAsync(cancellationToken);
                }

                return result;
            }, cancellationToken);
}
