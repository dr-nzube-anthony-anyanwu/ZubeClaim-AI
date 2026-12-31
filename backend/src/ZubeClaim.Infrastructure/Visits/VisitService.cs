using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ZubeClaim.Application.Authorizations;
using ZubeClaim.Application.Coverage;
using ZubeClaim.Application.Security;
using ZubeClaim.Application.Visits;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Visits;
using ZubeClaim.Infrastructure.Claims;
using ZubeClaim.Infrastructure.Coverage;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Visits;

/// <summary>
/// One day of care at one clinic. Each step locks the visit first, so two colleagues take turns.
/// Requests and claims keep their own rules; this only saves typing.
/// </summary>
public sealed class VisitService(ActorTransaction transactions, AuditTrail audit, IAuthorizationService authorizations, TimeProvider clock,
    IOptions<OverviewOptions> overviews) : IVisitService
{
    private sealed record Label(Guid VisitId, string Insurer, string MemberNumber, string PlanName);
    private sealed record CheckedPerson(Guid InsurerId, Guid MemberId, Guid EnrollmentId, DateOnly ServiceDate);
    private sealed record RequestRow(Guid Id, string State, DateOnly? ValidUntil, string[] Services, bool IsOpen, bool IsOver, bool IsTreated);
    private sealed record ServiceRow(string Code, string Description, string Category, bool IsCovered, bool NeedsAuthorization, bool AsksEye);

    // ---------------------------------------------------------------- reading

    public Task<IReadOnlyList<VisitSummary>> ListAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<VisitSummary>>(actor, async database =>
        {
            var now = clock.GetUtcNow();
            var visits = await database.Visits.AsNoTracking().OrderByDescending(v => v.CreatedAt).Take(200).ToListAsync(cancellationToken);
            var ids = visits.Select(v => v.Id).ToList();
            var totals = await database.VisitLines.AsNoTracking().Where(l => ids.Contains(l.VisitId)).GroupBy(l => l.VisitId)
                .Select(g => new { g.Key, Total = g.Sum(l => l.Amount) }).ToDictionaryAsync(g => g.Key, g => g.Total, cancellationToken);
            var labels = await LabelsAsync(database, cancellationToken);
            return [.. visits.Where(v => labels.ContainsKey(v.Id)).Select(v => new VisitSummary(v.Id, labels[v.Id].Insurer, labels[v.Id].MemberNumber, v.ServiceDate, v.State,
                v.IsUsable(now), totals.GetValueOrDefault(v.Id), v.CreatedAt))];
        }, cancellationToken);

    public Task<VisitView?> GetAsync(Actor actor, Guid visitId, CancellationToken cancellationToken) =>
        RunAsync(actor, async database =>
        {
            var visit = await database.Visits.AsNoTracking().SingleOrDefaultAsync(v => v.Id == visitId, cancellationToken);
            if (visit is null || !(await LabelsAsync(database, cancellationToken)).TryGetValue(visitId, out var label))
            {
                return null;
            }

            var lines = await LinesAsync(database, visitId, cancellationToken);
            var requests = actor.Organization!.Duties.HasAny(ClinicDuties.InsuranceDesk)
                ? await FullRequestsAsync(database, visitId, lines, cancellationToken)
                // The front desk learns where a request stands. Its reason, code and notes stay at the insurance desk.
                : [.. (await RequestsAsync(database, visitId, cancellationToken)).Select(r => new VisitRequestView(r.Id, Enum.Parse<AuthorizationState>(r.State), null, r.ValidUntil, r.Services, [], r.IsOver, r.IsTreated))];
            var claim = await ActiveClaim(database, visitId).AsNoTracking().SingleOrDefaultAsync(cancellationToken);
            var checkedUntil = await database.EligibilityChecks.Where(c => c.Id == visit.EligibilityCheckId).Select(c => c.ExpiresAt).SingleAsync(cancellationToken);
            return new VisitView(visit.Id, label.Insurer, label.MemberNumber, label.PlanName, visit.ServiceDate, visit.LastDay, visit.State, visit.IsUsable(clock.GetUtcNow()), visit.Version,
                checkedUntil, visit.ReferredBy, visit.ReferredOn,
                [.. lines.Select(l => new VisitLineView(l.Id, l.ServiceCode, l.Description, l.Quantity, l.UnitPrice, l.Amount, l.Eye))],
                requests,
                claim is null ? null : new VisitClaimView(claim.Id, ClaimService.Shown(claim.State, true)));
        }, cancellationToken);

    private static async Task<IReadOnlyList<VisitRequestView>> FullRequestsAsync(ZubeClaimDbContext database, Guid visitId, List<VisitLine> lines, CancellationToken cancellationToken)
    {
        var requests = await database.Authorizations.AsNoTracking().Where(a => a.VisitId == visitId).OrderBy(a => a.CreatedAt).ToListAsync(cancellationToken);
        var ids = requests.Select(a => a.Id).ToList();
        var waiting = (await RequestsAsync(database, visitId, cancellationToken)).ToDictionary(r => r.Id);
        var asked = (await database.AuthorizationLines.AsNoTracking().Where(l => ids.Contains(l.AuthorizationId)).OrderBy(l => l.Position).ToListAsync(cancellationToken)).ToLookup(l => l.AuthorizationId);
        // The clinic does not learn that a second reviewer is being asked.
        return [.. requests.Select(a => new VisitRequestView(a.Id, a.State is AuthorizationState.AwaitingSecondApproval ? AuthorizationState.UnderReview : a.State, a.Code, a.ValidUntil,
            [.. asked[a.Id].Select(l => l.Description)],
            a.State is AuthorizationState.Refused or AuthorizationState.Cancelled or AuthorizationState.Withdrawn ? [] : [.. lines.Where(l => asked[a.Id].Any(r => Asks(r, l))).Select(l => l.Id)],
            waiting.GetValueOrDefault(a.Id)?.IsOver ?? false, waiting.GetValueOrDefault(a.Id)?.IsTreated ?? false))];
    }

    private static Task<List<RequestRow>> RequestsAsync(ZubeClaimDbContext database, Guid visitId, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<RequestRow>($"""
            SELECT id AS "Id", state AS "State", valid_until AS "ValidUntil", services AS "Services", is_open AS "IsOpen", is_over AS "IsOver", is_treated AS "IsTreated" FROM app.visit_requests({visitId})
            """).ToListAsync(cancellationToken);

    public Task<IReadOnlyList<VisitServiceView>?> ListServicesAsync(Actor actor, Guid visitId, CancellationToken cancellationToken) =>
        RunAsync(actor, async database => !await database.Visits.AnyAsync(v => v.Id == visitId, cancellationToken) ? null
            : (IReadOnlyList<VisitServiceView>?)[.. (await ServicesAsync(database, visitId, cancellationToken))
                .Select(s => new VisitServiceView(s.Code, s.Description, Enum.Parse<ServiceCategory>(s.Category), s.IsCovered, s.NeedsAuthorization, s.AsksEye))
                .OrderBy(s => s.Category).ThenBy(s => s.Description, StringComparer.Ordinal)], cancellationToken);

    // ---------------------------------------------------------------- the clinic's steps

    public Task<Guid?> OpenAsync(Actor actor, Guid eligibilityCheckId, CancellationToken cancellationToken) =>
        RunAsync(actor, async database =>
        {
            var provider = actor.Organization!.Id;
            var person = await PersonAsync(database, eligibilityCheckId, cancellationToken);
            if (person is null)
            {
                return (Guid?)null;
            }

            // Two receptionists who start the same visit get the same one.
            await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({provider.ToString() + person.EnrollmentId + person.ServiceDate}, 8))", cancellationToken);
            var open = await database.Visits.SingleOrDefaultAsync(v => v.ProviderId == provider && v.EnrollmentId == person.EnrollmentId && v.ServiceDate == person.ServiceDate
                && v.State == VisitState.Open, cancellationToken);
            if (open is not null && open.IsUsable(clock.GetUtcNow()))
            {
                if (open.EligibilityCheckId != eligibilityCheckId)
                {
                    open.CheckedAgain(eligibilityCheckId);
                    await database.SaveChangesAsync(cancellationToken);
                }

                return open.Id;
            }

            var visit = Visit.Open(provider, person.InsurerId, person.MemberId, person.EnrollmentId, eligibilityCheckId, person.ServiceDate, actor.UserId, clock.GetUtcNow());
            database.Visits.Add(visit);
            audit.Add("visit.opened", actor.UserId, provider, visit.Id);
            await database.SaveChangesAsync(cancellationToken);
            return visit.Id;
        }, cancellationToken);

    public Task<bool> SetContentAsync(Actor actor, Guid visitId, int version, VisitContent content, CancellationToken cancellationToken) =>
        ChangeAsync(actor, visitId, version, async (database, visit, now) =>
        {
            var added = await BuildLinesAsync(database, visitId, content.Lines, now, cancellationToken);
            visit.Describe(content.ReferredBy, content.ReferredOn);
            database.VisitLines.RemoveRange(await database.VisitLines.Where(l => l.VisitId == visitId).ToListAsync(cancellationToken));
            database.VisitLines.AddRange(added);
            await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public async Task<EligibilityResult?> CheckAgainAsync(Actor actor, Guid visitId, int version, CancellationToken cancellationToken)
    {
        EligibilityResult? answer = null;
        var found = await ChangeAsync(actor, visitId, version, async (database, visit, now) =>
        {
            var (status, check) = await EligibilityService.RecheckAsync(database, visit, actor.UserId, overviews.Value.MostPerHour, now, cancellationToken);
            answer = new EligibilityResult(status, check is null ? null : new EligibilityAnswer(check.Id, check.Outcome, check.Reason, null, null, check.ExpiresAt, false, false));
            if (check is null)
            {
                return;
            }

            await database.SaveChangesAsync(cancellationToken);
            visit.CheckedAgain(check.Id);
            audit.Add("eligibility.checked", actor.UserId, visit.ProviderId, check.Id);
            await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
        return found ? answer : null;
    }

    public async Task<Guid?> RequestAsync(Actor actor, Guid visitId, IReadOnlyList<Guid> lineIds, string reason, string? lateReason, Guid creationKey, CancellationToken cancellationToken)
    {
        var request = await RunAsync(actor, async database =>
        {
            var visit = await database.Visits.AsNoTracking().SingleOrDefaultAsync(v => v.Id == visitId, cancellationToken);
            if (visit is null)
            {
                return null;
            }

            visit.RequireUsable(clock.GetUtcNow());
            await RequireFreshAsync(database, visit, cancellationToken);
            var chosen = (await LinesAsync(database, visitId, cancellationToken)).Where(l => lineIds.Contains(l.Id)).ToList();
            return chosen.Count == lineIds.Distinct().Count()
                ? new NewAuthorization(visit.EligibilityCheckId, reason, lateReason, [.. chosen.Select(l => new RequestedService(l.ServiceCode, l.Quantity, l.UnitPrice, l.Eye))], visitId)
                : throw new ClaimConflictException("The services of this visit changed. Reload it and try again.");
        }, cancellationToken, ClinicDuties.InsuranceDesk);
        return request is null ? null : await authorizations.RequestAsync(actor, request, creationKey, cancellationToken);
    }

    public Task<Guid?> PrepareClaimAsync(Actor actor, Guid visitId, bool again, CancellationToken cancellationToken) =>
        RunAsync(actor, async database =>
        {
            // First the claim, then the visit: sending a claim locks them in the same order.
            await database.Database.ExecuteSqlAsync($"SELECT FROM app.claims WHERE visit_id = {visitId} AND state <> 'Cancelled' FOR UPDATE", cancellationToken);
            var visit = await LockedAsync(database, visitId, cancellationToken);
            if (visit is null)
            {
                return (Guid?)null;
            }

            var now = clock.GetUtcNow();
            var claim = await ActiveClaim(database, visitId).SingleOrDefaultAsync(cancellationToken);
            if (claim is not null && !again)
            {
                return claim.Id;
            }

            visit.RequireUsable(now);
            var lines = await LinesAsync(database, visitId, cancellationToken);
            if (lines.Count == 0)
            {
                throw new DomainRuleException("Add at least one service to the visit first.");
            }

            ClaimRevision revision;
            if (claim is null)
            {
                await RequireFreshAsync(database, visit, cancellationToken);
                claim = Claim.Create(visit.ProviderId, visit.InsurerId, visit.MemberId, visit.EnrollmentId, visit.EligibilityCheckId, Guid.NewGuid(), visit.ServiceDate, actor.UserId, now, visitId);
                database.Claims.Add(claim);
                await database.SaveChangesAsync(cancellationToken);
                revision = ClaimRevision.Create(claim.Id, 1, now);
                database.ClaimRevisions.Add(revision);
                database.ClaimEvents.Add(ClaimEvent.Record(claim, null, actor.UserId, null, now));
                audit.Add("claim.created", actor.UserId, visit.ProviderId, claim.Id);
                await database.SaveChangesAsync(cancellationToken);
            }
            else
            {
                revision = await database.ClaimRevisions.SingleAsync(r => r.ClaimId == claim.Id && r.Number == claim.CurrentRevision, cancellationToken);
                database.ClaimLines.RemoveRange(await database.ClaimLines.Where(l => l.RevisionId == revision.Id).ToListAsync(cancellationToken));
            }

            var filled = lines.Select((l, i) => ClaimLine.Create(revision.Id, i + 1, l.ServiceCode, l.Description, l.Quantity, l.UnitPrice, now, l.Eye)).ToList();
            database.ClaimLines.AddRange(filled);
            revision.SetContent(revision.Note ?? visit.ReferralNote, filled);

            // Everything that was approved for this visit and is not used elsewhere.
            var approved = await database.Authorizations.AsNoTracking().Where(a => a.VisitId == visitId && a.Code != null
                && !database.ClaimAuthorizations.Any(k => k.AuthorizationId == a.Id && k.EndedAt == null)).OrderBy(a => a.CreatedAt).ToListAsync(cancellationToken);
            foreach (var authorization in approved.Where(a => a.Fits(claim)))
            {
                database.ClaimAuthorizations.Add(claim.Use(authorization, now));
                audit.Add("claim.authorization_used", actor.UserId, visit.ProviderId, claim.Id);
            }

            // A claim's version rises by exactly one with each saved change; filling it is one change.
            var version = database.Entry(claim).Property(c => c.Version);
            version.CurrentValue = version.OriginalValue + 1;
            await database.SaveChangesAsync(cancellationToken);
            return claim.Id;
        }, cancellationToken, ClinicDuties.InsuranceDesk);

    public Task<bool> CloseAsync(Actor actor, Guid visitId, int version, CancellationToken cancellationToken) =>
        ChangeAsync(actor, visitId, version, async (database, visit, _) =>
        {
            if (await ActiveClaim(database, visitId).AnyAsync(cancellationToken))
            {
                throw new ClaimConflictException("Cancel the claim draft first, or send it.");
            }

            if ((await RequestsAsync(database, visitId, cancellationToken)).Any(r => r.IsOpen))
            {
                throw new ClaimConflictException("Cancel the requests of this visit first. Otherwise the patient's benefit stays set aside for nothing.");
            }

            visit.Close();
            audit.Add("visit.closed", actor.UserId, visit.ProviderId, visitId);
            await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    // ---------------------------------------------------------------- shared

    /// <summary>The rules for services of a visit, and for the other choice of a quotation.</summary>
    internal static async Task<List<VisitLine>> BuildLinesAsync(ZubeClaimDbContext database, Guid visitId, IReadOnlyList<NewVisitLine> lines, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (lines.Count > VisitLine.Most)
        {
            throw new DomainRuleException($"A visit can have at most {VisitLine.Most} services.");
        }

        var known = (await ServicesAsync(database, visitId, cancellationToken)).ToDictionary(s => s.Code);
        if (lines.FirstOrDefault(l => !known.ContainsKey(l.ServiceCode)) is not null)
        {
            throw new DomainRuleException("Choose services from the patient's plan. Anything else can be added on the claim.");
        }

        var added = lines.Select((l, i) => VisitLine.Create(visitId, i + 1, l.ServiceCode, known[l.ServiceCode].Description, l.Quantity, l.UnitPrice, l.Eye, now)).ToList();
        if (added.FirstOrDefault(l => known[l.ServiceCode].AsksEye && !l.Eye.IsNamed()) is { } unnamed)
        {
            throw new DomainRuleException($"Say which eye: {unnamed.ServiceCode}. The plan asks for it.");
        }

        Eyes.RequireOneLineEach(added);
        _ = Naira.Require(added.Sum(l => l.Amount), "total");
        return added;
    }

    private static bool Asks(AuthorizationLine asked, VisitLine line) => asked.ServiceCode == line.ServiceCode && asked.Eye == line.Eye;

    private static IQueryable<Claim> ActiveClaim(ZubeClaimDbContext database, Guid visitId) =>
        database.Claims.Where(c => c.VisitId == visitId && c.State != ClaimState.Cancelled);

    private static async Task RequireFreshAsync(ZubeClaimDbContext database, Visit visit, CancellationToken cancellationToken)
    {
        if (await PersonAsync(database, visit.EligibilityCheckId, cancellationToken) is null)
        {
            throw new DomainRuleException("The coverage check of this visit is older than 24 hours. Select \"Check cover again\" first.");
        }
    }

    private static Task<CheckedPerson?> PersonAsync(ZubeClaimDbContext database, Guid checkId, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<CheckedPerson>($"""
            SELECT insurer_id AS "InsurerId", member_id AS "MemberId", enrollment_id AS "EnrollmentId", service_date AS "ServiceDate" FROM app.claimable_check({checkId})
            """).SingleOrDefaultAsync(cancellationToken);

    internal static Task<List<VisitLine>> LinesAsync(ZubeClaimDbContext database, Guid visitId, CancellationToken cancellationToken) =>
        database.VisitLines.AsNoTracking().Where(l => l.VisitId == visitId).OrderBy(l => l.Position).ToListAsync(cancellationToken);

    private static Task<List<ServiceRow>> ServicesAsync(ZubeClaimDbContext database, Guid visitId, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<ServiceRow>($"""
            SELECT code AS "Code", description AS "Description", category AS "Category", is_covered AS "IsCovered", needs_authorization AS "NeedsAuthorization", asks_eye AS "AsksEye"
            FROM app.visit_services({visitId})
            """).ToListAsync(cancellationToken);

    private static Task<Dictionary<Guid, Label>> LabelsAsync(ZubeClaimDbContext database, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<Label>($"""
            SELECT visit_id AS "VisitId", insurer AS "Insurer", member_number AS "MemberNumber", plan_name AS "PlanName" FROM app.visit_labels()
            """).ToDictionaryAsync(l => l.VisitId, cancellationToken);

    internal static Task<Visit?> LockedAsync(ZubeClaimDbContext database, Guid visitId, CancellationToken cancellationToken) =>
        database.Visits.FromSql($"SELECT * FROM app.visits WHERE id = {visitId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);

    private Task<bool> ChangeAsync(Actor actor, Guid visitId, int version, Func<ZubeClaimDbContext, Visit, DateTimeOffset, Task> work, CancellationToken cancellationToken) =>
        RunAsync(actor, async database =>
        {
            if (await LockedAsync(database, visitId, cancellationToken) is not { } visit)
            {
                return false;
            }

            var now = clock.GetUtcNow();
            visit.RequireUsable(now);
            visit.RequireVersion(version);
            await work(database, visit, now);
            return true;
        }, cancellationToken);

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Task<T>> work, CancellationToken cancellationToken, ClinicDuties duties = ClinicDuties.FrontDesk | ClinicDuties.InsuranceDesk) =>
        transactions.RunAsync(actor.UserId, actor.RequireDuty(duties).Id, work, cancellationToken);
}
