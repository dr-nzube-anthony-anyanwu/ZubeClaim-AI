using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ZubeClaim.Application.Coverage;
using ZubeClaim.Application.Security;
using ZubeClaim.Application.Visits;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Visits;
using ZubeClaim.Infrastructure.Coverage;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Visits;

/// <summary>
/// Estimates for the patient of a visit (ADR-041). The amounts show what is left of a benefit, so everybody here needs two-step sign-in,
/// like for the overview of benefits.
/// </summary>
public sealed class QuotationService(ActorTransaction transactions, AuditTrail audit, TimeProvider clock, IOptions<OverviewOptions> overviews) : IQuotationService
{
    private sealed record AgreedRow(string Code, string Eye, Guid LineId, int Units, decimal UnitCap, decimal Allowed);
    private const int MostShown = 20;

    public Task<IReadOnlyList<QuotationView>?> ListAsync(Actor actor, Guid visitId, CancellationToken cancellationToken) =>
        RunAsync(actor, async database =>
        {
            if (await database.Visits.AsNoTracking().SingleOrDefaultAsync(v => v.Id == visitId, cancellationToken) is not { } visit)
            {
                return null;
            }

            var now = clock.GetUtcNow();
            var quotations = await database.Quotations.AsNoTracking().Where(q => q.VisitId == visitId).OrderByDescending(q => q.VisitVersion).Take(MostShown).ToListAsync(cancellationToken);
            var ids = quotations.Select(q => q.Id).ToList();
            var lines = (await database.QuotationLines.AsNoTracking().Where(l => ids.Contains(l.QuotationId)).OrderBy(l => l.Position).ToListAsync(cancellationToken)).ToLookup(l => l.QuotationId);
            return (IReadOnlyList<QuotationView>?)[.. quotations.Select(q => new QuotationView(q.Id, q.CreatedAt, q.ValidUntil, q.IsCurrent(visit, now), q.ChosenOption, q.ChosenAt, q.IsOutdated(visit),
                Options(lines[q.Id], l => l.Option, l => new QuotedLineView(l.Description, l.Quantity, l.Amount, l.Eye, l.Finding, l.Allowed, l.InsurerPays), l => l.InsurerPaysIfAgreed)))];
        }, cancellationToken);

    /// <summary>For the clinic and for the patient the same: cheaper for the patient first.</summary>
    internal static IReadOnlyList<QuotedOptionView> Options<T>(IEnumerable<T> lines, Func<T, int> option, Func<T, QuotedLineView> view, Func<T, decimal> ifAgreed) =>
        [.. lines.GroupBy(option).Select(g =>
        {
            var shown = g.Select(view).ToList();
            var (total, insurer) = (shown.Sum(l => l.Amount), shown.Sum(l => l.InsurerPays));
            return new QuotedOptionView(g.Key, total, total - insurer, insurer, shown.Any(l => l.Finding is CoverageReason.AuthorizationMissing) ? total - g.Sum(ifAgreed) : null, shown);
        }).OrderBy(o => o.PatientPays).ThenBy(o => o.Number)];

    public Task<(EligibilityStatus Status, Guid? Id)?> MakeAsync(Actor actor, Guid visitId, int version, IReadOnlyList<NewVisitLine>? other, CancellationToken cancellationToken) =>
        RunAsync<(EligibilityStatus, Guid?)?>(actor, async database =>
        {
            if (!overviews.Value.Enabled || await VisitService.LockedAsync(database, visitId, cancellationToken) is not { } visit)
            {
                return null;
            }

            var now = clock.GetUtcNow();
            visit.RequireUsable(now);
            visit.RequireVersion(version);
            var own = await VisitService.LinesAsync(database, visitId, cancellationToken);
            var second = other is null ? [] : await VisitService.BuildLinesAsync(database, visitId, other, now, cancellationToken);
            if (other is not null && (second.Count == 0 || Same(own, second)))
            {
                throw new DomainRuleException("The other choice must have services, and differ from the visit.");
            }

            var (status, check) = await EligibilityService.RecheckAsync(database, visit, actor.UserId, overviews.Value.MostPerHour, now, cancellationToken);
            if (check is null)
            {
                return (status, null);
            }

            await database.SaveChangesAsync(cancellationToken);
            visit.CheckedAgain(check.Id);
            audit.Add("eligibility.overview_opened", actor.UserId, visit.ProviderId, check.Id);
            await database.SaveChangesAsync(cancellationToken);
            if (check.Outcome is not CoverageOutcome.Covered)
            {
                return (status, null); // the question stays on record, only the estimate is missing
            }

            var plan = (await database.Database.SqlQueryRaw<CareRow>(CareRow.Columns + " FROM app.quotation_facts({0})", visitId).ToListAsync(cancellationToken)).ToDictionary(r => r.Code);
            var agreed = await database.Database.SqlQuery<AgreedRow>($"""
                SELECT code AS "Code", eye AS "Eye", line_id AS "LineId", units AS "Units", unit_cap AS "UnitCap", allowed AS "Allowed" FROM app.visit_agreed({visitId})
                """).ToListAsync(cancellationToken);
            var quotation = Quotation.Make(visit, own.Count, second.Count, actor.UserId, now);
            database.Quotations.Add(quotation);
            audit.Add("visit.quotation_made", actor.UserId, visit.ProviderId, quotation.Id);
            await database.SaveChangesAsync(cancellationToken);
            foreach (var (option, lines) in new[] { (1, own), (2, second) })
            {
                var estimates = Estimate.Work([.. lines.Select(l => ((IPricedLine)l, CareRow.Facts(plan, l, AgreedFor(agreed, l))))], plan.Values.First().YearlyLeft, visit.ServiceDate);
                database.QuotationLines.AddRange(lines.Zip(estimates, (line, estimate) => QuotationLine.Create(quotation.Id, option, line, estimate, now)));
            }

            await database.SaveChangesAsync(cancellationToken);
            return (EligibilityStatus.Answered, quotation.Id);
        }, cancellationToken);

    public Task<bool> ChooseAsync(Actor actor, Guid visitId, Guid quotationId, int choice, CancellationToken cancellationToken) =>
        RunAsync(actor, async database =>
        {
            if (await VisitService.LockedAsync(database, visitId, cancellationToken) is not { } visit
                || await database.Quotations.SingleOrDefaultAsync(q => q.Id == quotationId && q.VisitId == visitId, cancellationToken) is not { } quotation)
            {
                return false;
            }

            var now = clock.GetUtcNow();
            visit.RequireUsable(now);
            quotation.Choose(choice, visit, actor.UserId, now);
            audit.Add("visit.quotation_chosen", actor.UserId, visit.ProviderId, quotationId);
            await database.SaveChangesAsync(cancellationToken);
            if (choice is 2)
            {
                var chosen = await database.QuotationLines.AsNoTracking().Where(l => l.QuotationId == quotationId && l.Option == 2).OrderBy(l => l.Position).ToListAsync(cancellationToken);
                var lines = await VisitService.BuildLinesAsync(database, visitId, [.. chosen.Select(l => new NewVisitLine(l.ServiceCode, l.Quantity, l.UnitPrice, l.Eye))], now, cancellationToken);
                database.VisitLines.RemoveRange(await database.VisitLines.Where(l => l.VisitId == visitId).ToListAsync(cancellationToken));
                database.VisitLines.AddRange(lines);
                visit.Describe(visit.ReferredBy, visit.ReferredOn);
                await database.SaveChangesAsync(cancellationToken);
            }

            return true;
        }, cancellationToken);

    /// <summary>What the insurer agreed to for this visit. If two answers fit, nobody guesses: the clinic chooses on the claim.</summary>
    private static AuthorizedService? AgreedFor(List<AgreedRow> agreed, VisitLine line) =>
        agreed.Where(a => a.Code == line.ServiceCode && Enum.Parse<EyeSide>(a.Eye).Fits(line.Eye)).ToList() is [var one] ? new AuthorizedService(one.LineId, one.Units, one.UnitCap, one.Allowed) : null;

    internal static bool Same(IEnumerable<IPricedLine> one, IEnumerable<IPricedLine> other)
    {
        static List<(string, int, decimal, EyeSide)> Key(IEnumerable<IPricedLine> lines) => [.. lines.Select(l => (l.ServiceCode, l.Quantity, l.UnitPrice, l.Eye)).Order()];
        return Key(one).SequenceEqual(Key(other));
    }

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Task<T>> work, CancellationToken cancellationToken)
    {
        var clinic = actor.RequireDuty(ClinicDuties.FrontDesk | ClinicDuties.InsuranceDesk);
        return actor.UsedTwoSteps ? transactions.RunAsync(actor.UserId, clinic.Id, work, cancellationToken) : throw new DomainRuleException("First set up two-step sign-in.");
    }
}
