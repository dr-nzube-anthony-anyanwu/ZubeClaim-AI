using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Security;
using ZubeClaim.Application.Visits;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Visits;
using ZubeClaim.Infrastructure.Coverage;
using ZubeClaim.Infrastructure.Persistence;
using ZubeClaim.Infrastructure.Visits;

namespace ZubeClaim.Infrastructure.Claims;

/// <summary>"Is this claim complete?" (ADR-041). It changes nothing and stops nothing: sending has its own rules.</summary>
public sealed class ReadinessService(ActorTransaction transactions, TimeProvider clock) : IReadinessService
{
    private sealed record AgreedRow(Guid ClaimLineId, string Code, int Choices, Guid? LineId, int? Units, decimal? UnitCap, decimal? Allowed);

    public Task<IReadOnlyList<ReadinessItem>?> LookAsync(Actor actor, Guid claimId, CancellationToken cancellationToken) =>
        transactions.RunAsync(actor.UserId, actor.RequireDuty(ClinicDuties.InsuranceDesk).Id, async database =>
        {
            var claim = await database.Claims.AsNoTracking().SingleOrDefaultAsync(c => c.Id == claimId, cancellationToken);
            if (claim is not { ContentIsOpen: true })
            {
                return null;
            }

            var lines = await (from r in database.ClaimRevisions.AsNoTracking()
                               join l in database.ClaimLines.AsNoTracking() on r.Id equals l.RevisionId
                               where r.ClaimId == claimId && r.Number == claim.CurrentRevision
                               orderby l.Position
                               select l).ToListAsync(cancellationToken);
            var found = new List<ReadinessItem>();
            void Note(ReadinessKind kind, IEnumerable<string>? codes = null, DateOnly? until = null)
            {
                var named = codes?.Distinct().Order(StringComparer.Ordinal).ToList() ?? [];
                if (codes is null || named.Count > 0)
                {
                    found.Add(new ReadinessItem(kind, kind.Stops(), named, until));
                }
            }

            if (lines.Count == 0)
            {
                Note(ReadinessKind.NoServices);
                return found;
            }

            Note(ReadinessKind.FileNotScanned, await database.ClaimDocuments.AsNoTracking().Where(d => d.ClaimId == claimId && d.Scan != ScanStatus.Clean).Select(d => d.FileName).ToListAsync(cancellationToken));
            Note(ReadinessKind.EyeMissing, await database.Database.SqlQuery<string>($"SELECT code AS \"Value\" FROM app.claim_eyes_missing({claimId})").ToListAsync(cancellationToken));

            var current = lines.Select(l => l.Id).ToHashSet();
            var agreed = (await database.Database.SqlQuery<AgreedRow>($"""
                SELECT claim_line_id AS "ClaimLineId", code AS "Code", choices AS "Choices", line_id AS "LineId", units AS "Units", unit_cap AS "UnitCap", allowed AS "Allowed" FROM app.claim_authorized({claimId})
                """).ToListAsync(cancellationToken)).Where(a => current.Contains(a.ClaimLineId)).ToDictionary(a => a.ClaimLineId);
            Note(ReadinessKind.ApprovalMissing, agreed.Values.Where(a => a.LineId is null && a.Choices == 0).Select(a => a.Code));
            Note(ReadinessKind.ApprovalChoice, agreed.Values.Where(a => a.LineId is null && a.Choices > 1).Select(a => a.Code));
            var soon = BusinessCalendar.Today(clock.GetUtcNow()).AddDays(ReadinessRules.SoonDays);
            foreach (var ending in await database.Authorizations.AsNoTracking().Where(a => a.HeldUntil <= soon && a.Code != null
                && database.ClaimAuthorizations.Any(k => k.ClaimId == claimId && k.AuthorizationId == a.Id && k.EndedAt == null)).OrderBy(a => a.HeldUntil).ToListAsync(cancellationToken))
            {
                Note(ReadinessKind.ApprovalEndsSoon, [ending.Code!], ending.HeldUntil);
            }

            var plan = (await database.Database.SqlQueryRaw<CareRow>(CareRow.Columns + " FROM app.claim_facts({0})", claimId).ToListAsync(cancellationToken)).ToDictionary(r => r.Code);
            if (plan.Count == 0)
            {
                Note(ReadinessKind.CheckTooOld);
            }
            else
            {
                var estimates = Estimate.Work([.. lines.Select(l => ((IPricedLine)l, CareRow.Facts(plan, l, agreed.GetValueOrDefault(l.Id) is { LineId: { } line } a
                    ? new AuthorizedService(line, a.Units!.Value, a.UnitCap!.Value, a.Allowed!.Value) : null)))], plan.Values.First().YearlyLeft, claim.ServiceDate);
                static bool Unpaid(CoverageReason why) => why is not (CoverageReason.None or CoverageReason.AuthorizationMissing or CoverageReason.BenefitUsedUp or CoverageReason.YearlyLimitUsedUp);
                Note(ReadinessKind.NotPaid, estimates.Where(e => Unpaid(e.Finding)).Select(e => e.Line.ServiceCode));
                var counted = estimates.Where(e => e.Finding is CoverageReason.None or CoverageReason.BenefitUsedUp or CoverageReason.YearlyLimitUsedUp).ToList();
                decimal Limit(EstimatedLine e) => Math.Min(plan[e.Line.ServiceCode].Price, agreed.GetValueOrDefault(e.Line.Id)?.UnitCap ?? decimal.MaxValue);
                Note(ReadinessKind.PriceAbovePlan, counted.Where(e => e.Line.UnitPrice > Limit(e)).Select(e => e.Line.ServiceCode));
                Note(ReadinessKind.MoreThanLeft, counted.Where(e => e.Allowed < e.Line.Quantity * Math.Min(e.Line.UnitPrice, Limit(e))).Select(e => e.Line.ServiceCode));
            }

            if (claim.VisitId is { } visit && !QuotationService.Same(lines, await VisitService.LinesAsync(database, visit, cancellationToken)))
            {
                Note(ReadinessKind.DiffersFromVisit);
            }

            return (IReadOnlyList<ReadinessItem>?)found;
        }, cancellationToken);
}
