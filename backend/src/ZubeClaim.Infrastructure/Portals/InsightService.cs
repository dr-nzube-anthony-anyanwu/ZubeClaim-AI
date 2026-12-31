using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Portals;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Outside;
using ZubeClaim.Domain.Settlements;
using ZubeClaim.Domain.Visits;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Portals;

/// <summary>Numbers for home pages, and the activity record. Every query is limited to the person's own organization.</summary>
public sealed class InsightService(ActorTransaction transactions, TimeProvider clock) : IInsightService
{
    private const int PageSize = 50;
    private static readonly string[] Areas = ["claim", "authorization", "document", "settlement", "settings", "staff", "invitation", "member", "organization", "outside", "work"];

    public Task<IReadOnlyList<DashboardTile>> GetDashboardAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync(actor, (database, active) => active.Role switch
        {
            StaffRole.ProviderAdmin or StaffRole.ProviderClerk => ProviderAsync(database, BusinessCalendar.Today(clock.GetUtcNow()), active.Id, actor.UserId, active.Duties, cancellationToken),
            StaffRole.ClaimsReviewer => ReviewerAsync(database, actor.UserId, active.Id, cancellationToken),
            StaffRole.SettlementOfficer => OfficerAsync(database, actor.UserId, active.Id, cancellationToken),
            StaffRole.InsurerAdmin => InsurerAsync(database, active.Id, cancellationToken),
            StaffRole.Auditor => AuditorAsync(database, active.Id, cancellationToken),
            _ => throw new DomainRuleException("This role has its own page."),
        }, cancellationToken);

    public Task<IReadOnlyList<AuditLine>> ListAuditAsync(Actor actor, DateTimeOffset? before, string? area, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<AuditLine>>(actor, async (database, active) =>
        {
            if (!active.Role.IsAdministrator() && active.Role is not StaffRole.Auditor)
            {
                throw new DomainRuleException("This is for administrators and auditors.");
            }

            var entries = database.AuditEvents.AsNoTracking().Where(a => a.OrganizationId == active.Id);
            if (before is { } moment)
            {
                var limit = moment.ToUniversalTime();
                entries = entries.Where(a => a.At < limit);
            }

            if (area is not null)
            {
                var prefix = Areas.Contains(area) ? area + "." : throw new DomainRuleException("Choose an area from the list.");
                entries = entries.Where(a => a.Action.StartsWith(prefix));
            }

            var page = await entries.OrderByDescending(a => a.At).Take(PageSize).ToListAsync(cancellationToken);
            var people = page.Select(a => a.ActorId).Distinct().ToList();
            // Only our own staff are named. Anyone else, such as an insured person, is not.
            var names = await (from m in database.StaffMemberships.AsNoTracking()
                               join u in database.Users on m.UserId equals u.Id
                               where m.OrganizationId == active.Id && people.Contains(u.Id)
                               select new { u.Id, u.DisplayName }).ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);
            return [.. page.Select(a => new AuditLine(a.At, a.Action,
                a.ActorId is { } who && names.TryGetValue(who, out var name) ? name : a.Action.EndsWith("_by_guardian", StringComparison.Ordinal) ? "A parent or guardian" : a.Action.StartsWith("member.", StringComparison.Ordinal) || a.Action.EndsWith("_by_member", StringComparison.Ordinal) ? "An insured member" : "Someone else",
                a.Succeeded, a.Detail))];
        }, cancellationToken);

    private static async Task<IReadOnlyList<DashboardTile>> ProviderAsync(ZubeClaimDbContext database, DateOnly today, Guid provider, Guid me, ClinicDuties duties, CancellationToken cancellationToken)
    {
        var groups = await database.Claims.Where(c => c.ProviderId == provider)
            .GroupBy(c => new { c.State, Accepted = c.AcceptedAt != null }).Select(g => new { g.Key.State, g.Key.Accepted, Count = g.Count() })
            .ToListAsync(cancellationToken);
        int Count(params ClaimState[] states) => groups.Where(g => states.Contains(g.State)).Sum(g => g.Count);
        var requests = database.Authorizations.Where(a => a.ProviderId == provider);
        var toAccept = groups.Where(g => g.State is ClaimState.PartiallyApproved && !g.Accepted).Sum(g => g.Count);
        List<DashboardTile> all =
        [
            new(DashboardKey.OpenVisits, true, await database.Visits.CountAsync(v => v.State == VisitState.Open && v.ServiceDate >= today.AddDays(-Visit.DaysAfterCare), cancellationToken)),
            // Written down by a colleague, and nobody has checked it yet.
            new(DashboardKey.OutsideToCheck, true, await database.OutsideRecords.CountAsync(r => (r.State == OutsideState.Recorded || r.State == OutsideState.Doubted) && r.RecordedBy != me
                && !database.OutsideFiles.Any(f => f.RecordId == r.Id && f.UploadedBy == me), cancellationToken)),
            new(DashboardKey.Drafts, true, Count(ClaimState.Draft)),
            new(DashboardKey.QuestionsForUs, true, Count(ClaimState.NeedsInformation)),
            new(DashboardKey.DecisionsToAccept, true, toAccept),
            new(DashboardKey.AuthorizationQuestions, true, await requests.CountAsync(a => a.State == AuthorizationState.NeedsInformation, cancellationToken)),
            new(DashboardKey.NoAnswerInTime, true, await database.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM app.work_list() w WHERE w.kind = 'Authorization' AND w.state IN ('Requested', 'UnderReview') AND w.is_over AND NOT w.is_treated")
                .SingleAsync(cancellationToken)),
            new(DashboardKey.AuthorizationsToUse, false, await requests.CountAsync(a => a.HeldUntil >= today
                && (a.State == AuthorizationState.Approved || a.State == AuthorizationState.PartiallyApproved)
                && !database.ClaimAuthorizations.Any(k => k.AuthorizationId == a.Id && k.EndedAt == null), cancellationToken)),
            // A large decision that still needs a second approval stays hidden inside this number.
            new(DashboardKey.WithInsurer, false, Count(ClaimState.Submitted, ClaimState.UnderReview, ClaimState.Resubmitted, ClaimState.AppealPending, ClaimState.AwaitingSecondApproval)),
            new(DashboardKey.Refused, false, Count(ClaimState.Denied)),
            new(DashboardKey.AwaitingPayment, false, Count(ClaimState.Approved, ClaimState.PartiallyApproved, ClaimState.SettlementPending, ClaimState.SettlementFailed) - toAccept),
            await PaidAsync(database.Settlements.Where(s => s.ProviderId == provider), cancellationToken),
        ];
        return [.. all.Where(t => duties.HasAny(DutiesFor(t.Key)))];
    }

    /// <summary>A number is shown to the people whose work it is.</summary>
    private static ClinicDuties DutiesFor(DashboardKey key) => key switch
    {
        DashboardKey.OpenVisits => ClinicDuties.FrontDesk | ClinicDuties.InsuranceDesk,
        DashboardKey.DecisionsToAccept or DashboardKey.WithInsurer or DashboardKey.Refused or DashboardKey.AwaitingPayment or DashboardKey.Paid => ClinicDuties.InsuranceDesk | ClinicDuties.Billing,
        _ => ClinicDuties.InsuranceDesk,
    };

    private static async Task<IReadOnlyList<DashboardTile>> ReviewerAsync(ZubeClaimDbContext database, Guid me, Guid insurer, CancellationToken cancellationToken)
    {
        var fresh = await database.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM app.claims c WHERE c.insurer_id = {insurer} AND c.state IN ('Submitted', 'Resubmitted') AND app.may_decide(c.id)
            """).SingleAsync(cancellationToken);
        var appeals = await database.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM app.claims c WHERE c.insurer_id = {insurer} AND c.state = 'AppealPending' AND app.may_decide(c.id)
            """).SingleAsync(cancellationToken);
        var second = await database.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM app.claims c JOIN app.claim_decisions d ON d.claim_id = c.id
            WHERE c.insurer_id = {insurer} AND c.state = 'AwaitingSecondApproval' AND app.may_confirm(d.id)
            """).SingleAsync(cancellationToken);
        var requests = await database.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM app.authorizations a WHERE a.insurer_id = {insurer} AND a.state = 'Requested' AND app.may_decide_authorization(a.id)
            """).SingleAsync(cancellationToken);
        var overdue = await database.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM app.authorizations a CROSS JOIN LATERAL app.answer_clocks(ARRAY[a.id]) c
            WHERE a.insurer_id = {insurer} AND a.state IN ('Requested', 'UnderReview', 'AwaitingSecondApproval') AND c.is_over
            """).SingleAsync(cancellationToken);
        var requestsToConfirm = await database.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM app.authorizations a JOIN app.authorization_decisions d ON d.authorization_id = a.id
            WHERE a.insurer_id = {insurer} AND a.state = 'AwaitingSecondApproval' AND app.may_confirm_authorization(d.id)
            """).SingleAsync(cancellationToken);
        var mineToAuthorize = await database.Authorizations.CountAsync(a => a.InsurerId == insurer && a.State == AuthorizationState.UnderReview && a.AssignedTo == me, cancellationToken);
        var mine = await database.Claims.CountAsync(c => c.InsurerId == insurer && c.State == ClaimState.UnderReview && c.AssignedTo == me, cancellationToken);
        return
        [
            new(DashboardKey.MyReviews, true, mine),
            new(DashboardKey.NewClaims, true, fresh),
            new(DashboardKey.Appeals, true, appeals),
            new(DashboardKey.SecondApprovals, true, second),
            new(DashboardKey.MyAuthorizationReviews, true, mineToAuthorize),
            new(DashboardKey.OverdueRequests, true, overdue),
            new(DashboardKey.NewAuthorizations, true, requests),
            new(DashboardKey.AuthorizationSecondApprovals, true, requestsToConfirm),
        ];
    }

    private sealed record Payable(int Count, decimal Amount);

    private static async Task<IReadOnlyList<DashboardTile>> OfficerAsync(ZubeClaimDbContext database, Guid me, Guid insurer, CancellationToken cancellationToken)
    {
        var ready = await database.Database.SqlQuery<Payable>($"""
            SELECT count(*)::int AS "Count", COALESCE(sum(d.insurer_pays), 0) AS "Amount" FROM app.claims c CROSS JOIN LATERAL app.effective_decision(c.id) d
            WHERE c.insurer_id = {insurer} AND app.is_payable(c.id) AND app.may_pay(c.id)
            """).SingleAsync(cancellationToken);
        var open = await database.Settlements.Where(s => s.InsurerId == insurer
                && (s.State == SettlementState.Prepared || s.State == SettlementState.Failed || s.State == SettlementState.Sending))
            .Select(s => new { s.State, Mine = s.PreparedBy == me }).ToListAsync(cancellationToken);
        return
        [
            new(DashboardKey.ReadyToPay, true, ready.Count, ready.Amount),
            new(DashboardKey.ToAuthorize, true, open.Count(s => s.State is not SettlementState.Sending && !s.Mine)),
            new(DashboardKey.PaymentsWithoutAnswer, true, open.Count(s => s.State is SettlementState.Sending)),
            await PaidAsync(database.Settlements.Where(s => s.InsurerId == insurer), cancellationToken),
        ];
    }

    private async Task<IReadOnlyList<DashboardTile>> InsurerAsync(ZubeClaimDbContext database, Guid insurer, CancellationToken cancellationToken)
    {
        var today = BusinessCalendar.Today(clock.GetUtcNow());
        ClaimState[] finished = [ClaimState.Settled, ClaimState.Reversed, ClaimState.Denied];
        return
        [
            new(DashboardKey.Members, false, await database.InsuredMembers.CountAsync(m => m.InsurerId == insurer, cancellationToken)),
            new(DashboardKey.EnrolledToday, false, await database.Enrollments
                .Where(e => e.InsurerId == insurer && e.StartsOn <= today && e.EndsOn >= today).Select(e => e.MemberId).Distinct().CountAsync(cancellationToken)),
            new(DashboardKey.OpenClaims, false, await database.Claims.CountAsync(c => c.InsurerId == insurer && !finished.Contains(c.State), cancellationToken)),
            .. await AnsweredInTimeAsync(database, insurer, cancellationToken),
            await PaidAsync(database.Settlements.Where(s => s.InsurerId == insurer), cancellationToken),
        ];
    }

    /// <summary>In percent, for the last 30 days. Nothing is shown while nothing was answered.</summary>
    private static async Task<IReadOnlyList<DashboardTile>> AnsweredInTimeAsync(ZubeClaimDbContext database, Guid insurer, CancellationToken cancellationToken) =>
        await database.Database.SqlQuery<int?>($"SELECT app.answered_in_time({insurer}) AS \"Value\"").SingleAsync(cancellationToken) is { } percent
            ? [new DashboardTile(DashboardKey.AnsweredInTime, false, percent)]
            : [];

    /// <summary>Adds how often hints helped, and how many decisions of the last 90 days just avoided a second approval (TR-30).</summary>
    private async Task<IReadOnlyList<DashboardTile>> AuditorAsync(ZubeClaimDbContext database, Guid insurer, CancellationToken cancellationToken)
    {
        var limit = await database.Database.SqlQuery<decimal>($"SELECT app.second_approval_above({insurer}) AS \"Value\"").SingleAsync(cancellationToken);
        var (low, since) = (limit * 0.9m, clock.GetUtcNow().AddDays(-90));
        var answers = await (from a in database.HintReviews
                             join h in database.ClaimHints on a.HintId equals h.Id
                             where h.InsurerId == insurer
                             select a.IsUseful).ToListAsync(cancellationToken);
        var close = await (from d in database.ClaimDecisions
                           join c in database.Claims on d.ClaimId equals c.Id
                           where c.InsurerId == insurer && d.DecidedAt > since && d.InsurerPays >= low && d.InsurerPays <= limit
                           select d.Id).CountAsync(cancellationToken);
        return
        [
            .. await InsurerAsync(database, insurer, cancellationToken),
            new(DashboardKey.HintsUseful, false, answers.Count(useful => useful)),
            new(DashboardKey.HintsNotUseful, false, answers.Count(useful => !useful)),
            new(DashboardKey.DecisionsJustBelowLimit, false, close),
        ];
    }

    /// <summary>Claims paid and not taken back, and what was paid after reversals.</summary>
    private static async Task<DashboardTile> PaidAsync(IQueryable<Settlement> settlements, CancellationToken cancellationToken)
    {
        var sums = await settlements.Where(s => s.State == SettlementState.Paid).GroupBy(s => s.Kind)
            .Select(g => new { g.Key, Count = g.Count(), Sum = g.Sum(s => s.Amount) }).ToDictionaryAsync(g => g.Key, cancellationToken);
        var (paid, back) = (sums.GetValueOrDefault(SettlementKind.Payment), sums.GetValueOrDefault(SettlementKind.Reversal));
        return new DashboardTile(DashboardKey.Paid, false, (paid?.Count ?? 0) - (back?.Count ?? 0), (paid?.Sum ?? 0) - (back?.Sum ?? 0));
    }

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, ActiveOrganization, Task<T>> work, CancellationToken cancellationToken) =>
        actor is { Organization: { } active, MustSetUpTwoSteps: false }
            ? transactions.RunAsync(actor.UserId, active.Id, database => work(database, active), cancellationToken)
            : throw new DomainRuleException("First finish setting up your account.");
}
