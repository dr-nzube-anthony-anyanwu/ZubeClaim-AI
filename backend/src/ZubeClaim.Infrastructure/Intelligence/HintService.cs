using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Intelligence;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Intelligence;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Intelligence;

public sealed class HintService(ActorTransaction transactions, AuditTrail audit, TimeProvider clock) : IHintService
{
    public Task<HintsView?> GetAsync(Actor actor, Guid claimId, CancellationToken cancellationToken) =>
        RunAsync(actor, StaffRole.Auditor, async database =>
        {
            var claim = await database.Claims.AsNoTracking().SingleOrDefaultAsync(c => c.Id == claimId, cancellationToken);
            if (claim is null)
            {
                return null;
            }

            var check = await database.ClaimChecks.AsNoTracking().Where(k => k.ClaimId == claimId).OrderByDescending(k => k.Revision).FirstOrDefaultAsync(cancellationToken);
            var hints = await (from h in database.ClaimHints.AsNoTracking()
                               join r in database.HintReviews on h.Id equals r.HintId into answers
                               from r in answers.DefaultIfEmpty()
                               where h.ClaimId == claimId && check != null && h.Revision == check.Revision
                               select new HintView(h.Id, h.Kind, h.Strength, h.Detail, h.RelatedClaimId, h.CreatedAt, r == null ? null : r.IsUseful, r == null ? null : r.Note))
                .ToListAsync(cancellationToken);
            // Row rules give auditors no readings and no documents: words from documents can be medical.
            var documents = await database.ClaimDocuments.AsNoTracking().Where(d => d.ClaimId == claimId).OrderBy(d => d.UploadedAt).ToListAsync(cancellationToken);
            var readings = await database.DocumentReadings.AsNoTracking().Where(r => r.ClaimId == claimId).ToDictionaryAsync(r => r.DocumentId, cancellationToken);
            return new HintsView(check?.State, [.. hints.OrderByDescending(h => h.Strength).ThenBy(h => h.Kind)],
                readings.Count == 0 ? [] : await DescribeAsync(database, claim, documents, readings, cancellationToken),
                documents.Count(d => !readings.ContainsKey(d.Id)));
        }, cancellationToken);

    public Task<bool> ReviewAsync(Actor actor, Guid claimId, Guid hintId, bool isUseful, string note, CancellationToken cancellationToken) =>
        RunAsync(actor, StaffRole.ClaimsReviewer, async database =>
        {
            var claim = await database.Claims.AsNoTracking().SingleOrDefaultAsync(c => c.Id == claimId, cancellationToken);
            if (claim is null || !await database.ClaimHints.AnyAsync(h => h.Id == hintId && h.ClaimId == claimId, cancellationToken))
            {
                return false;
            }

            claim.RequireReviewer(actor.UserId);
            if (await database.HintReviews.AnyAsync(r => r.HintId == hintId, cancellationToken))
            {
                throw new ClaimConflictException("This hint already has an answer.");
            }

            database.HintReviews.Add(HintReview.Create(hintId, isUseful, note, actor.UserId, clock.GetUtcNow()));
            audit.Add("claim.hint_answered", actor.UserId, claim.InsurerId, claimId);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public Task<bool> CorrectAsync(Actor actor, Guid claimId, Guid valueId, string value, CancellationToken cancellationToken) =>
        RunAsync(actor, StaffRole.ClaimsReviewer, async database =>
        {
            var claim = await database.Claims.AsNoTracking().SingleOrDefaultAsync(c => c.Id == claimId, cancellationToken);
            var known = await (from v in database.ReadingValues
                               join r in database.DocumentReadings on v.DocumentId equals r.DocumentId
                               where v.Id == valueId && r.ClaimId == claimId
                               select v.Id).AnyAsync(cancellationToken);
            if (claim is null || !known)
            {
                return false;
            }

            claim.RequireReviewer(actor.UserId);
            database.ReadingCorrections.Add(ReadingCorrection.Create(valueId, value, actor.UserId, clock.GetUtcNow()));
            audit.Add("document.reading_corrected", actor.UserId, claim.InsurerId, claimId);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public Task<bool> RetryAsync(Actor actor, Guid claimId, CancellationToken cancellationToken) =>
        RunAsync(actor, StaffRole.ClaimsReviewer, database => database.Database
            .SqlQuery<bool>($"SELECT app.retry_check({claimId}) AS \"Value\"").SingleAsync(cancellationToken), cancellationToken);

    private static async Task<IReadOnlyList<ReadingView>> DescribeAsync(ZubeClaimDbContext database, Claim claim, IReadOnlyList<ClaimDocument> documents,
        IReadOnlyDictionary<Guid, DocumentReading> readings, CancellationToken cancellationToken)
    {
        var ids = readings.Keys.ToList();
        var values = (await database.ReadingValues.AsNoTracking().Where(v => ids.Contains(v.DocumentId)).OrderBy(v => v.Position).ToListAsync(cancellationToken))
            .ToLookup(v => v.DocumentId);
        var valueIds = values.SelectMany(v => v).Select(v => v.Id).ToList();
        var corrections = (await database.ReadingCorrections.AsNoTracking().Where(c => valueIds.Contains(c.ValueId)).OrderBy(c => c.At).ToListAsync(cancellationToken))
            .GroupBy(c => c.ValueId).ToDictionary(g => g.Key, g => g.Last().Value);
        var revision = await database.ClaimRevisions.AsNoTracking().Where(r => r.ClaimId == claim.Id && r.SubmittedAt != null)
            .OrderByDescending(r => r.Number).FirstAsync(cancellationToken);
        var lines = await database.ClaimLines.AsNoTracking().Where(l => l.RevisionId == revision.Id).ToListAsync(cancellationToken);
        var label = await database.Database.SqlQuery<Label>(
            $"SELECT partner AS \"Partner\", member_number AS \"MemberNumber\" FROM app.claim_labels() WHERE claim_id = {claim.Id}").SingleAsync(cancellationToken);
        var claimed = new ClaimedValues(label.Partner, label.MemberNumber, claim.ServiceDate, revision.Total,
            [.. lines.Select(l => new HintItem(l.ServiceCode, l.Quantity, l.UnitPrice, null))]);
        return [.. documents.Where(d => readings.ContainsKey(d.Id)).Select(d => new ReadingView(d.Id, d.FileName, readings[d.Id].Status, readings[d.Id].Pages, readings[d.Id].UsedOcr,
            [.. values[d.Id].Select(v => new ReadingValueView(v.Id, v.Name, v.Status, v.Value, v.Code, v.Quantity, v.Page, v.Quote, v.Confidence,
                DocumentComparison.Compare(v.AsRead(), claimed), Claimed(v, claimed), corrections.GetValueOrDefault(v.Id)))]))];
    }

    private sealed record Label(string Partner, string MemberNumber);

    private static string? Claimed(ReadingValue value, ClaimedValues claimed) => value.Name switch
    {
        ValueName.ClinicName => claimed.Clinic,
        ValueName.MemberNumber => claimed.MemberNumber,
        ValueName.ServiceDate => claimed.ServiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        ValueName.Total => claimed.Total.ToString("0.00", CultureInfo.InvariantCulture),
        _ => claimed.Items.FirstOrDefault(i => i.Code == value.Code) is { } item
            ? string.Create(CultureInfo.InvariantCulture, $"{item.Quantity} x {item.Code}, {item.Quantity * item.UnitPrice:0.00}")
            : null,
    };

    private Task<T> RunAsync<T>(Actor actor, StaffRole alsoAllowed, Func<ZubeClaimDbContext, Task<T>> work, CancellationToken cancellationToken) =>
        actor is { Organization: { } active, MustSetUpTwoSteps: false } && (active.Role is StaffRole.ClaimsReviewer || active.Role == alsoAllowed)
            ? transactions.RunAsync(actor.UserId, active.Id, work, cancellationToken)
            : throw new DomainRuleException("This is for the insurer's claims reviewers.");
}
