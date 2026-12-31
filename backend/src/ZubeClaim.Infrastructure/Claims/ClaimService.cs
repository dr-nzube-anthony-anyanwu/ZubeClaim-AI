using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Claims;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Intelligence;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Settlements;
using ZubeClaim.Infrastructure.Coverage;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Claims;

/// <summary>
/// Runs each step in one transaction: lock the claim, check, change, write the history and the audit entry.
/// The lock makes people who act at the same moment take turns.
/// </summary>
public sealed class ClaimService(ActorTransaction transactions, AuditTrail audit, ProtectedFiles files,
    TimeProvider clock) : IClaimService
{
    private sealed record Label(Guid ClaimId, string Partner, string MemberNumber, string PlanName);
    private sealed record AuthorizedRow(Guid ClaimLineId, string Code, Guid? AuthorizationId, int Choices, Guid? LineId, int? Units, decimal? UnitCap, decimal? Allowed);
    private sealed record TotalRow(Guid ClaimId, decimal Total);
    private sealed record MoneyRow(int Number, string Outcome, decimal Submitted, decimal Allowed, decimal MemberPays, decimal InsurerPays, DateTimeOffset At);
    private sealed record CheckedPerson(Guid InsurerId, Guid MemberId, Guid EnrollmentId, DateOnly ServiceDate);

    // ---------------------------------------------------------------- reading

    public Task<IReadOnlyList<ClaimSummary>> ListAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<ClaimSummary>>(actor, async database =>
        {
            var claims = await database.Claims.AsNoTracking().OrderByDescending(c => c.CreatedAt).Take(200).ToListAsync(cancellationToken);
            var ids = claims.Select(c => c.Id).ToList();
            // Billing may know the total, but not the services and notes of a version. The database adds it up by duty.
            var totals = actor.Organization!.Type is OrganizationType.Provider
                ? await database.Database.SqlQuery<TotalRow>($"SELECT claim_id AS \"ClaimId\", total AS \"Total\" FROM app.claim_totals()").ToDictionaryAsync(r => r.ClaimId, r => r.Total, cancellationToken)
                : (await database.ClaimRevisions.AsNoTracking().Where(r => ids.Contains(r.ClaimId)).Select(r => new { r.ClaimId, r.Number, r.Total }).ToListAsync(cancellationToken))
                    .GroupBy(r => r.ClaimId).ToDictionary(g => g.Key, g => g.MaxBy(r => r.Number)!.Total);
            var labels = await LabelsAsync(database, cancellationToken);
            return [.. claims.Where(c => labels.ContainsKey(c.Id)).Select(c => new ClaimSummary(
                c.Id, labels[c.Id].Partner, labels[c.Id].MemberNumber, c.ServiceDate, Shown(c.State, c.ProviderId == actor.Organization!.Id),
                totals.GetValueOrDefault(c.Id), c.AssignedTo == actor.UserId, c.CreatedAt))];
        }, cancellationToken);

    public Task<ClaimView?> GetAsync(Actor actor, Guid claimId, CancellationToken cancellationToken) =>
        RunAsync(actor, async database =>
        {
            var claim = await database.Claims.AsNoTracking().SingleOrDefaultAsync(c => c.Id == claimId, cancellationToken);
            if (claim is null || !(await LabelsAsync(database, cancellationToken)).TryGetValue(claimId, out var label))
            {
                return null;
            }

            var ours = claim.ProviderId == actor.Organization!.Id;
            var revisions = await database.ClaimRevisions.AsNoTracking().Where(r => r.ClaimId == claimId)
                .OrderBy(r => r.Number).ToListAsync(cancellationToken);
            var revisionIds = revisions.Select(r => r.Id).ToList();
            var lines = await database.ClaimLines.AsNoTracking().Where(l => revisionIds.Contains(l.RevisionId))
                .OrderBy(l => l.Position).ToListAsync(cancellationToken);
            // Only the insurer sees what the plan allows; a clinic would otherwise learn the price list.
            var allowances = ours
                ? []
                : await AllowancesByLineAsync(database, claim, lines, cancellationToken);
            var documents = await database.ClaimDocuments.AsNoTracking().Where(d => d.ClaimId == claimId)
                .OrderBy(d => d.UploadedAt).ToListAsync(cancellationToken);
            var decisions = await database.ClaimDecisions.AsNoTracking().Where(d => d.ClaimId == claimId)
                .OrderBy(d => d.Round).ToListAsync(cancellationToken);
            var confirmations = await database.DecisionConfirmations.AsNoTracking()
                .Where(k => decisions.Select(d => d.Id).Contains(k.DecisionId)).ToDictionaryAsync(k => k.DecisionId, cancellationToken);
            var payments = await database.Settlements.AsNoTracking().Where(s => s.ClaimId == claimId && s.State == SettlementState.Paid)
                .OrderBy(s => s.CompletedAt).ToListAsync(cancellationToken);
            var history = await database.ClaimEvents.AsNoTracking().Where(e => e.ClaimId == claimId)
                .OrderBy(e => e.ClaimVersion).ToListAsync(cancellationToken);
            var linked = await LinkedAsync(database, claimId, cancellationToken);
            var current = revisions.LastOrDefault(r => ours || r.SubmittedAt is not null)?.Id;
            var authorized = (await AuthorizedAsync(database, claimId, cancellationToken)).ToDictionary(a => a.ClaimLineId);
            var without = lines.Where(l => l.RevisionId == current).Select(l => authorized.GetValueOrDefault(l.Id)).OfType<AuthorizedRow>().Where(a => a.LineId is null).ToLookup(a => a.Choices > 1, a => a.Code);
            return new ClaimView(claim.Id, label.Partner, label.MemberNumber, label.PlanName, claim.ServiceDate, Shown(claim.State, ours), claim.Version,
                claim.AssignedTo == actor.UserId, ours ? null : await LimitLeftAsync(database, claim, cancellationToken),
                [.. revisions.Select(r => new ClaimRevisionView(r.Number, r.Note, r.Total, r.SubmittedAt,
                    [.. lines.Where(l => l.RevisionId == r.Id).Select(l => new ClaimLineView(l.Id, l.ServiceCode, l.Description,
                        l.Quantity, l.UnitPrice, l.Amount, allowances.GetValueOrDefault(l.Id)?.Finding, allowances.GetValueOrDefault(l.Id)?.Most,
                        allowances.GetValueOrDefault(l.Id)?.Suggested, allowances.GetValueOrDefault(l.Id)?.Benefit, l.Eye, allowances.GetValueOrDefault(l.Id)?.Part,
                        authorized.GetValueOrDefault(l.Id)?.AuthorizationId))]))],
                [.. documents.Select(d => new ClaimDocumentView(d.Id, revisions.Single(r => r.Id == d.RevisionId).Number, d.FileName, d.Size, d.Scan,
                    ours && revisions.Single(r => r.Id == d.RevisionId).SubmittedAt is null))],
                [.. decisions.Select(d => new ClaimDecisionView(d.Round, d.Outcome, d.Reason, d.Note, d.Submitted, d.Allowed, d.MemberPays, d.InsurerPays, d.DecidedAt,
                    !ours && d.NeedsSecondApproval, confirmations.GetValueOrDefault(d.Id)?.Agreed, confirmations.GetValueOrDefault(d.Id)?.Note, d.DecidedBy == actor.UserId))],
                [.. history.Where(e => !ours || (e.To is not ClaimState.AwaitingSecondApproval && e.From is not ClaimState.AwaitingSecondApproval)
                        || e.To is ClaimState.Approved or ClaimState.PartiallyApproved)
                    .Select(e => new ClaimEventView(e.To, e.Revision, e.Note, !e.ByMember && IsOurs(e, ours), e.ByMember, e.ByGuardian, e.At))],
                claim.AcceptedAt is not null,
                [.. payments.Select(s => new ClaimPaymentView(s.Kind is SettlementKind.Reversal, s.Amount, s.Reference!, s.CompletedAt!.Value))],
                new ClaimAuthorizationView([.. linked.Select(a => new LinkedAuthorization(a.Id, a.Code!, a.ValidUntil!.Value))],
                    [.. without[false].Distinct().Order(StringComparer.Ordinal)], [.. without[true].Distinct().Order(StringComparer.Ordinal)]), ours ? claim.VisitId : null);
        }, cancellationToken);

    public Task<ClaimMoneyView?> GetMoneyAsync(Actor actor, Guid claimId, CancellationToken cancellationToken)
    {
        RequireSide(actor, ClaimParty.Provider, ClinicDuties.InsuranceDesk | ClinicDuties.Billing);
        return RunAsync(actor, async database =>
        {
            var claim = await database.Claims.AsNoTracking().SingleOrDefaultAsync(c => c.Id == claimId, cancellationToken);
            if (claim is null || !(await LabelsAsync(database, cancellationToken)).TryGetValue(claimId, out var label))
            {
                return null;
            }

            var total = await database.Database.SqlQuery<TotalRow>($"SELECT claim_id AS \"ClaimId\", total AS \"Total\" FROM app.claim_totals() WHERE claim_id = {claimId}").SingleOrDefaultAsync(cancellationToken);
            var decisions = await database.Database.SqlQuery<MoneyRow>($"""
                SELECT number AS "Number", outcome AS "Outcome", submitted AS "Submitted", allowed AS "Allowed", member_pays AS "MemberPays", insurer_pays AS "InsurerPays", at AS "At" FROM app.claim_money({claimId})
                """).ToListAsync(cancellationToken);
            var payments = await database.Settlements.AsNoTracking().Where(s => s.ClaimId == claimId && s.State == SettlementState.Paid).OrderBy(s => s.CompletedAt).ToListAsync(cancellationToken);
            return new ClaimMoneyView(claim.Id, label.Partner, label.MemberNumber, claim.ServiceDate, Shown(claim.State, true), claim.Version, total?.Total ?? 0, claim.AcceptedAt is not null,
                [.. decisions.OrderBy(d => d.Number).Select(d => new ClaimMoneyDecision(d.Number, Enum.Parse<ClaimState>(d.Outcome), d.Submitted, d.Allowed, d.MemberPays, d.InsurerPays, d.At))],
                [.. payments.Select(s => new ClaimPaymentView(s.Kind is SettlementKind.Reversal, s.Amount, s.Reference!, s.CompletedAt!.Value))]);
        }, cancellationToken);
    }

    // ---------------------------------------------------------------- the clinic's steps

    public Task<Guid?> CreateAsync(Actor actor, Guid eligibilityCheckId, Guid creationKey, CancellationToken cancellationToken) =>
        AsProviderAsync(actor, async database =>
        {
            var provider = actor.Organization!.Id;
            // The same key again returns the first claim. A lock makes two identical requests take turns.
            await database.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({provider.ToString() + creationKey}, 5))", cancellationToken);
            var existing = await database.Claims.AsNoTracking()
                .SingleOrDefaultAsync(c => c.ProviderId == provider && c.CreationKey == creationKey, cancellationToken);
            if (existing is not null)
            {
                return existing.EligibilityCheckId == eligibilityCheckId
                    ? existing.Id
                    : throw new ClaimConflictException("This request key was already used for another claim.");
            }

            var person = await database.Database.SqlQuery<CheckedPerson>($"""
                SELECT insurer_id AS "InsurerId", member_id AS "MemberId", enrollment_id AS "EnrollmentId", service_date AS "ServiceDate"
                FROM app.claimable_check({eligibilityCheckId})
                """).SingleOrDefaultAsync(cancellationToken);
            if (person is null)
            {
                return (Guid?)null;
            }

            var now = clock.GetUtcNow();
            var claim = Claim.Create(provider, person.InsurerId, person.MemberId, person.EnrollmentId,
                eligibilityCheckId, creationKey, person.ServiceDate, actor.UserId, now);
            database.Claims.Add(claim);
            await database.SaveChangesAsync(cancellationToken);
            database.ClaimRevisions.Add(ClaimRevision.Create(claim.Id, 1, now));
            Record(database, actor, claim, null, "claim.created", null);
            await database.SaveChangesAsync(cancellationToken);
            return claim.Id;
        }, cancellationToken);

    public Task<bool> SetContentAsync(Actor actor, Guid claimId, int version, string? note, IReadOnlyList<NewClaimLine> lines,
        CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Provider, claimId, version, async (database, claim) =>
        {
            claim.RequireOpenContent();
            if (lines.Count > ClaimLine.Most)
            {
                throw new DomainRuleException($"A claim can have at most {ClaimLine.Most} services.");
            }

            var now = clock.GetUtcNow();
            var revision = await OpenRevisionAsync(database, claim, cancellationToken);
            database.ClaimLines.RemoveRange(await database.ClaimLines.Where(l => l.RevisionId == revision.Id).ToListAsync(cancellationToken));
            var linked = (await LinkedAsync(database, claimId, cancellationToken)).Select(a => a.Id).ToHashSet();
            if (lines.Any(l => l.AuthorizationId is { } chosen && !linked.Contains(chosen)))
            {
                throw new DomainRuleException("Choose only an authorization that is linked to this claim.");
            }

            var added = lines.Select((l, i) => ClaimLine.Create(
                revision.Id, i + 1, l.ServiceCode, l.Description, l.Quantity, l.UnitPrice, now, l.Eye, l.AuthorizationId)).ToList();
            Eyes.RequireOneLineEach(added);
            database.ClaimLines.AddRange(added);
            revision.SetContent(note, added);
            claim.Touch();
            await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task<IReadOnlyList<UsableAuthorization>?> ListAuthorizationsAsync(Actor actor, Guid claimId, CancellationToken cancellationToken) =>
        AsProviderAsync(actor, async database =>
        {
            var claim = await database.Claims.AsNoTracking().SingleOrDefaultAsync(c => c.Id == claimId, cancellationToken);
            if (claim is null)
            {
                return null;
            }

            var approved = await database.Authorizations.AsNoTracking().Where(a => a.EnrollmentId == claim.EnrollmentId && a.Code != null
                && !database.ClaimAuthorizations.Any(k => k.AuthorizationId == a.Id && k.EndedAt == null)).OrderBy(a => a.TreatmentDate).ToListAsync(cancellationToken);
            return (IReadOnlyList<UsableAuthorization>?)[.. approved.Where(a => a.Fits(claim)).Select(a => new UsableAuthorization(a.Id, a.Code!, a.TreatmentDate, a.ValidUntil!.Value))];
        }, cancellationToken);

    public Task<bool> UseAuthorizationAsync(Actor actor, Guid claimId, int version, Guid authorizationId, bool remove, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Provider, claimId, version, async (database, claim) =>
        {
            var now = clock.GetUtcNow();
            var link = await database.ClaimAuthorizations.SingleOrDefaultAsync(k => k.AuthorizationId == authorizationId && k.EndedAt == null, cancellationToken);
            if (remove)
            {
                if (link?.ClaimId != claimId)
                {
                    throw new ClaimConflictException("This authorization is not linked to this claim.");
                }

                claim.StopUsing(link, now);
            }
            else
            {
                // Another clinic's authorization looks exactly like one that does not exist.
                var authorization = await database.Authorizations.AsNoTracking().SingleOrDefaultAsync(a => a.Id == authorizationId && a.ProviderId == claim.ProviderId, cancellationToken)
                    ?? throw new DomainRuleException("This authorization does not fit: it must be approved, for the same patient and plan, and valid on the day of treatment.");
                if (link is not null)
                {
                    throw new ClaimConflictException(link.ClaimId == claimId ? "This claim already uses this authorization." : "Another claim already uses this authorization.");
                }

                database.ClaimAuthorizations.Add(claim.Use(authorization, now));
            }

            audit.Add(remove ? "claim.authorization_removed" : "claim.authorization_used", actor.UserId, claim.ProviderId, claimId);
            await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task<bool> SubmitAsync(Actor actor, Guid claimId, int revision, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Provider, claimId, null, async (database, claim) =>
        {
            if (claim.CurrentRevision == revision && !claim.ContentIsOpen && claim.State is not ClaimState.Cancelled)
            {
                return; // pressing Submit twice: the first one already did it
            }

            claim.RequireOpenContent();
            if (claim.CurrentRevision != revision)
            {
                throw new ClaimConflictException("Someone changed this claim. Reload it and try again.");
            }

            var open = await OpenRevisionAsync(database, claim, cancellationToken);
            var documents = await database.ClaimDocuments.AsNoTracking().Where(d => d.ClaimId == claimId).ToListAsync(cancellationToken);
            if (documents.Any(d => d.Scan is not ScanStatus.Clean))
            {
                throw new DomainRuleException("Every document must pass the virus scan first. Scan or remove the others.");
            }

            var unnamed = await database.Database.SqlQuery<string>($"SELECT code AS \"Value\" FROM app.claim_eyes_missing({claimId})").ToListAsync(cancellationToken);
            if (unnamed.Count > 0)
            {
                throw new DomainRuleException($"Say which eye: {string.Join(", ", unnamed.Order(StringComparer.Ordinal))}. The plan asks for it.");
            }

            open.Submit(await database.ClaimLines.CountAsync(l => l.RevisionId == open.Id, cancellationToken), actor.UserId, clock.GetUtcNow());
            await database.SaveChangesAsync(cancellationToken);
            var next = claim.State is ClaimState.Draft ? ClaimState.Submitted : ClaimState.Resubmitted;
            await StepAsync(database, actor, claim, next, ClaimParty.Provider, "claim.submitted", null, cancellationToken);
        }, cancellationToken);

    public Task<bool> CancelAsync(Actor actor, Guid claimId, int version, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Provider, claimId, version, (database, claim) =>
            StepAsync(database, actor, claim, ClaimState.Cancelled, ClaimParty.Provider, "claim.cancelled", null, cancellationToken), cancellationToken);

    public Task<bool> AppealAsync(Actor actor, Guid claimId, int version, string reason, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Provider, claimId, version, (database, claim) =>
            StepAsync(database, actor, claim, ClaimState.AppealPending, ClaimParty.Provider, "claim.appealed", PlainNote.Require(reason), cancellationToken),
            cancellationToken);

    public Task<bool> AcceptAsync(Actor actor, Guid claimId, int version, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Provider, claimId, version, async (database, claim) =>
        {
            claim.Accept(clock.GetUtcNow());
            audit.Add("claim.accepted", actor.UserId, claim.ProviderId, claimId);
            await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken, ClinicDuties.InsuranceDesk | ClinicDuties.Billing);

    // ---------------------------------------------------------------- the insurer's steps

    public Task<bool> TakeAsync(Actor actor, Guid claimId, int version, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Reviewer, claimId, version, async (database, claim) =>
        {
            var may = await database.Database.SqlQuery<bool>($"SELECT app.may_decide({claimId}) AS \"Value\"").SingleAsync(cancellationToken);
            if (!may)
            {
                throw new DomainRuleException("You already decided this claim, or it is about you or your child. Another reviewer must take it.");
            }

            claim.AssignTo(actor.UserId);
            if (claim.State is ClaimState.UnderReview)
            {
                claim.Touch();
                audit.Add("claim.taken", actor.UserId, claim.InsurerId, claimId);
                await database.SaveChangesAsync(cancellationToken);
                return;
            }

            await StepAsync(database, actor, claim, ClaimState.UnderReview, ClaimParty.Reviewer, "claim.taken", null, cancellationToken);
        }, cancellationToken);

    public async Task<bool> ReleaseAsync(Actor actor, Guid claimId, int version, CancellationToken cancellationToken)
    {
        if (actor.Organization?.Role is not (StaffRole.InsurerAdmin or StaffRole.ClaimsReviewer))
        {
            throw new DomainRuleException("This is for insurer staff.");
        }

        return await ChangeAsync(actor, null, claimId, version, async (database, claim) =>
        {
            if (actor.Organization.Role is StaffRole.ClaimsReviewer)
            {
                claim.RequireReviewer(actor.UserId);
            }

            claim.Release();
            audit.Add("claim.released", actor.UserId, claim.InsurerId, claimId);
            await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    public Task<bool> AskForInformationAsync(Actor actor, Guid claimId, int version, string question, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Reviewer, claimId, version, async (database, claim) =>
        {
            claim.RequireReviewer(actor.UserId);
            var note = PlainNote.Require(question);
            var from = claim.State;
            claim.AskForInformation();
            Record(database, actor, claim, from, "claim.information_requested", note);
            await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public Task<bool> DecideAsync(Actor actor, Guid claimId, int version, IReadOnlyDictionary<Guid, decimal> amounts,
        DecisionReason reason, string? note, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Reviewer, claimId, version, async (database, claim) =>
        {
            claim.RequireReviewer(actor.UserId);
            var now = clock.GetUtcNow();
            var revision = await database.ClaimRevisions.AsNoTracking().Where(r => r.ClaimId == claimId && r.SubmittedAt != null)
                .OrderByDescending(r => r.Number).FirstAsync(cancellationToken);
            var lines = await database.ClaimLines.AsNoTracking().Where(l => l.RevisionId == revision.Id)
                .OrderBy(l => l.Position).ToListAsync(cancellationToken);
            if (await database.ClaimHints.AnyAsync(h => h.ClaimId == claimId && h.Revision == revision.Number && h.Strength == HintStrength.Strong
                && !database.HintReviews.Any(a => a.HintId == h.Id), cancellationToken))
            {
                throw new DomainRuleException("Something here is worth a closer look. Answer the marked hints first, then decide.");
            }

            var allowances = await AllowancesAsync(database, claim, lines, cancellationToken);
            var round = await database.ClaimDecisions.CountAsync(d => d.ClaimId == claimId, cancellationToken) + 1;
            var limit = await database.Database.SqlQuery<decimal>($"SELECT app.second_approval_above({claim.InsurerId}) AS \"Value\"").SingleAsync(cancellationToken);
            var (decision, decisionLines) = ClaimDecision.Make(
                claimId, revision.Id, round, allowances, amounts, reason, note, actor.UserId, now, limit);
            database.ClaimDecisions.Add(decision);
            await database.SaveChangesAsync(cancellationToken);
            database.ClaimDecisionLines.AddRange(decisionLines);

            // An appeal replaces what the earlier decision set aside.
            foreach (var earlier in await database.BenefitReservations
                .Where(r => r.ClaimId == claimId && r.ReleasedAt == null).ToListAsync(cancellationToken))
            {
                earlier.Release(now);
            }

            await database.SaveChangesAsync(cancellationToken);
            if (decision.InsurerPays > 0)
            {
                var plan = await database.Enrollments.Where(e => e.Id == claim.EnrollmentId).Select(e => e.PlanVersionId).SingleAsync(cancellationToken);
                database.BenefitReservations.Add(BenefitReservation.Create(claim, plan, decision, now));
                await database.SaveChangesAsync(cancellationToken);
            }

            // A large decision waits for a second reviewer; its text is not shown to the clinic yet.
            await (decision.NeedsSecondApproval
                ? StepAsync(database, actor, claim, ClaimState.AwaitingSecondApproval, ClaimParty.Reviewer, "claim.decided", null, cancellationToken)
                : StepAsync(database, actor, claim, decision.Outcome, ClaimParty.Reviewer, "claim.decided", decision.Note, cancellationToken));
        }, cancellationToken);

    public Task<bool> ConfirmAsync(Actor actor, Guid claimId, int version, bool agreed, string? note, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Reviewer, claimId, version, async (database, claim) =>
        {
            if (claim.State is not ClaimState.AwaitingSecondApproval)
            {
                throw new ClaimConflictException("This claim is not waiting for a second approval.");
            }

            var now = clock.GetUtcNow();
            var decision = await database.ClaimDecisions.AsNoTracking().Where(d => d.ClaimId == claimId)
                .OrderByDescending(d => d.Round).FirstAsync(cancellationToken);
            var may = await database.Database.SqlQuery<bool>($"SELECT app.may_confirm({decision.Id}) AS \"Value\"").SingleAsync(cancellationToken);
            if (!may)
            {
                throw new DomainRuleException("Another reviewer must confirm this decision.");
            }

            database.DecisionConfirmations.Add(DecisionConfirmation.Create(decision, agreed, note, actor.UserId, now));
            await database.SaveChangesAsync(cancellationToken);
            if (!agreed)
            {
                foreach (var held in await database.BenefitReservations
                    .Where(r => r.ClaimId == claimId && r.ReleasedAt == null).ToListAsync(cancellationToken))
                {
                    held.Release(now);
                }
            }

            await StepAsync(database, actor, claim, agreed ? decision.Outcome : ClaimState.UnderReview, ClaimParty.Reviewer,
                agreed ? "claim.confirmed" : "claim.returned", agreed ? decision.Note : null, cancellationToken);
        }, cancellationToken);

    // ---------------------------------------------------------------- documents

    public async Task<ClaimDocumentView?> AddDocumentAsync(
        Actor actor, Guid claimId, string fileName, byte[] content, CancellationToken cancellationToken)
    {
        var kind = ProtectedFiles.Recognize(content);
        ClaimDocument? document = null;
        var stored = false;
        try
        {
            var found = await ChangeAsync(actor, ClaimParty.Provider, claimId, null, async (database, claim) =>
            {
                claim.RequireOpenContent();
                if (await database.ClaimDocuments.CountAsync(d => d.ClaimId == claimId, cancellationToken) >= ClaimDocument.MostPerClaim)
                {
                    throw new DomainRuleException($"A claim can have at most {ClaimDocument.MostPerClaim} documents.");
                }

                var revision = await OpenRevisionAsync(database, claim, cancellationToken);
                document = ClaimDocument.Create(claimId, revision.Id, fileName, kind, content.Length,
                    SHA256.HashData(content), actor.UserId, clock.GetUtcNow());
                database.ClaimDocuments.Add(document);
                claim.Touch();
                audit.Add("document.uploaded", actor.UserId, claim.ProviderId, document.Id);
                await database.SaveChangesAsync(cancellationToken);
                await files.SaveAsync(document.Id, content, cancellationToken);
                stored = true;
            }, cancellationToken);
            if (!found)
            {
                return null;
            }
        }
        catch when (stored)
        {
            files.Delete(document!.Id); // the record was not saved, so the file must not stay
            throw;
        }

        var scan = await ScanDocumentAsync(actor, claimId, document!.Id, cancellationToken) ?? ScanStatus.Waiting;
        return new ClaimDocumentView(document.Id, 0, document.FileName, document.Size, scan, true);
    }

    public async Task<ScanStatus?> ScanDocumentAsync(Actor actor, Guid claimId, Guid documentId, CancellationToken cancellationToken)
    {
        var waiting = await AsProviderAsync(actor, database => database.ClaimDocuments.AsNoTracking()
            .SingleOrDefaultAsync(d => d.Id == documentId && d.ClaimId == claimId, cancellationToken), cancellationToken);
        if (waiting is null || waiting.Scan is not ScanStatus.Waiting)
        {
            return waiting?.Scan;
        }

        // The scan can take a while, so it happens outside any database transaction.
        var result = await files.ScanAsync(documentId, waiting.Sha256, cancellationToken);
        if (result is ScanStatus.Waiting)
        {
            return result;
        }

        var saved = await AsProviderAsync(actor, async database =>
        {
            var document = await database.ClaimDocuments.SingleOrDefaultAsync(d => d.Id == documentId, cancellationToken);
            if (document is null || document.Scan is not ScanStatus.Waiting)
            {
                return document?.Scan;
            }

            document.Record(result, clock.GetUtcNow());
            audit.Add(result is ScanStatus.Clean ? "document.clean" : "document.infected", actor.UserId, actor.Organization!.Id, documentId, result is ScanStatus.Clean);
            await database.SaveChangesAsync(cancellationToken);
            return document.Scan;
        }, cancellationToken);
        if (saved is ScanStatus.Infected)
        {
            files.Delete(documentId);
        }

        return saved;
    }

    public async Task<bool> RemoveDocumentAsync(Actor actor, Guid claimId, Guid documentId, CancellationToken cancellationToken)
    {
        var removed = false;
        await ChangeAsync(actor, ClaimParty.Provider, claimId, null, async (database, claim) =>
        {
            claim.RequireOpenContent();
            if (await database.ClaimDocuments.SingleOrDefaultAsync(d => d.Id == documentId && d.ClaimId == claimId, cancellationToken) is { } document)
            {
                database.ClaimDocuments.Remove(document);
                claim.Touch();
                audit.Add("document.removed", actor.UserId, claim.ProviderId, documentId);
                await database.SaveChangesAsync(cancellationToken);
                removed = true;
            }
        }, cancellationToken);
        if (removed)
        {
            files.Delete(documentId);
        }

        return removed;
    }

    public async Task<DocumentContent?> OpenDocumentAsync(Actor actor, Guid claimId, Guid documentId, CancellationToken cancellationToken)
    {
        var document = await RunAsync(actor, async database =>
        {
            var found = await database.ClaimDocuments.AsNoTracking()
                .SingleOrDefaultAsync(d => d.Id == documentId && d.ClaimId == claimId && d.Scan == ScanStatus.Clean, cancellationToken);
            if (found is not null)
            {
                audit.Add("document.opened", actor.UserId, actor.Organization!.Id, documentId);
                await database.SaveChangesAsync(cancellationToken);
            }

            return found;
        }, cancellationToken);
        return document is not null && await files.OpenAsync(documentId, document.Sha256, cancellationToken) is { } content
            ? new DocumentContent(document.FileName, document.ContentType, content)
            : null;
    }

    // ---------------------------------------------------------------- notices

    public Task<IReadOnlyList<NoticeView>> ListNoticesAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<NoticeView>>(actor, async database => await database.Notices.AsNoTracking()
            .OrderByDescending(n => n.CreatedAt).Take(50)
            .Select(n => new NoticeView(n.Id, n.ClaimId, n.State, n.AuthorizationId, n.AuthorizationState, n.CreatedAt, n.ReadAt != null)).ToListAsync(cancellationToken), cancellationToken);

    public Task<bool> ReadNoticeAsync(Actor actor, Guid noticeId, CancellationToken cancellationToken) =>
        RunAsync(actor, async database =>
        {
            var notice = await database.Notices.SingleOrDefaultAsync(n => n.Id == noticeId, cancellationToken);
            notice?.Read(clock.GetUtcNow());
            await database.SaveChangesAsync(cancellationToken);
            return notice is not null;
        }, cancellationToken);

    // ---------------------------------------------------------------- shared

    private async Task<bool> ChangeAsync(Actor actor, ClaimParty? side, Guid claimId, int? version,
        Func<ZubeClaimDbContext, Claim, Task> work, CancellationToken cancellationToken, ClinicDuties duties = ClinicDuties.InsuranceDesk)
    {
        RequireSide(actor, side, duties);
        return await RunAsync(actor, async database =>
        {
            var claim = await database.Claims.FromSql($"SELECT * FROM app.claims WHERE id = {claimId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);
            if (claim is null)
            {
                return false;
            }

            if (version is { } seen)
            {
                claim.RequireVersion(seen);
            }

            await work(database, claim);
            return true;
        }, cancellationToken);
    }

    private async Task StepAsync(ZubeClaimDbContext database, Actor actor, Claim claim, ClaimState next, ClaimParty by,
        string action, string? note, CancellationToken cancellationToken)
    {
        var from = claim.MoveTo(next, by);
        Record(database, actor, claim, from, action, note);
        await database.SaveChangesAsync(cancellationToken);
    }

    private void Record(ZubeClaimDbContext database, Actor actor, Claim claim, ClaimState? from, string action, string? note)
    {
        var now = clock.GetUtcNow();
        database.ClaimEvents.Add(ClaimEvent.Record(claim, from, actor.UserId, note, now));
        audit.Add(action, actor.UserId, actor.Organization!.Id, claim.Id);
        if (claim.State is not (ClaimState.Draft or ClaimState.Cancelled or ClaimState.AwaitingSecondApproval) && from is not ClaimState.AwaitingSecondApproval
            || (from is ClaimState.AwaitingSecondApproval && claim.State is not ClaimState.UnderReview))
        {
            database.Notices.Add(Notice.Create(
                claim.ProviderId == actor.Organization.Id ? claim.InsurerId : claim.ProviderId, claim, now));
        }
    }

    /// <summary>After a question from the insurer, the clinic works on a copy; the submitted content stays as it was.</summary>
    private async Task<ClaimRevision> OpenRevisionAsync(ZubeClaimDbContext database, Claim claim, CancellationToken cancellationToken)
    {
        var current = await database.ClaimRevisions.SingleOrDefaultAsync(
            r => r.ClaimId == claim.Id && r.Number == claim.CurrentRevision, cancellationToken);
        if (current is not null)
        {
            return current;
        }

        var now = clock.GetUtcNow();
        var last = await database.ClaimRevisions.AsNoTracking().Where(r => r.ClaimId == claim.Id)
            .OrderByDescending(r => r.Number).FirstAsync(cancellationToken);
        var next = ClaimRevision.Create(claim.Id, claim.CurrentRevision, now, last.Note, last.Total);
        database.ClaimRevisions.Add(next);
        await database.SaveChangesAsync(cancellationToken);
        database.ClaimLines.AddRange((await database.ClaimLines.AsNoTracking().Where(l => l.RevisionId == last.Id)
            .ToListAsync(cancellationToken)).Select(l => l.CopyTo(next.Id, now)));
        await database.SaveChangesAsync(cancellationToken);
        return next;
    }

    private static async Task<IReadOnlyList<LineAllowance>> AllowancesAsync(
        ZubeClaimDbContext database, Claim claim, IReadOnlyList<ClaimLine> lines, CancellationToken cancellationToken)
    {
        var enrollment = await database.Enrollments.AsNoTracking().SingleAsync(e => e.Id == claim.EnrollmentId, cancellationToken);
        var version = await database.PlanVersions.AsNoTracking().SingleAsync(v => v.Id == enrollment.PlanVersionId, cancellationToken);
        var contract = await database.Contracts.AsNoTracking().FirstOrDefaultAsync(c => c.ProviderId == claim.ProviderId
            && c.StartsOn <= claim.ServiceDate && (c.EndsOn == null || c.EndsOn >= claim.ServiceDate), cancellationToken);
        var first = await database.Database.SqlQuery<DateOnly>($"SELECT app.first_enrolled_on({enrollment.Id}) AS \"Value\"").SingleAsync(cancellationToken);
        var services = await database.PlanServices.AsNoTracking().Where(s => s.PlanVersionId == version.Id)
            .ToDictionaryAsync(s => s.Code, cancellationToken);
        var names = await database.PlanBenefits.AsNoTracking().Where(b => b.PlanVersionId == version.Id).ToDictionaryAsync(b => b.Id, b => b.Name, cancellationToken);
        var rooms = names.Count == 0 ? [] : (await database.Database.SqlQuery<RoomRow>(
                $"SELECT benefit_id AS \"BenefitId\", units_left AS \"UnitsLeft\", amount_left AS \"AmountLeft\", frames_left AS \"FramesLeft\", lenses_left AS \"LensesLeft\", larger_id AS \"LargerId\", larger AS \"Larger\", larger_left AS \"LargerLeft\" FROM app.claim_benefits({claim.Id})").ToListAsync(cancellationToken))
            .ToDictionary(r => r.BenefitId, r => r.ToRoom(names[r.BenefitId]));
        // A service without its authorization is worth nothing here, whatever the plan says.
        var authorized = (await AuthorizedAsync(database, claim.Id, cancellationToken)).ToDictionary(a => a.ClaimLineId);
        return LineAllowance.WorkAll([.. lines.Select(line => ((IPricedLine)line, new CoverageFacts(
            contract is null ? null : new DatePeriod(contract.StartsOn, contract.EndsOn),
            new EnrollmentFacts(new DatePeriod(enrollment.StartsOn, enrollment.EndsOn), first, version.Period),
            services.TryGetValue(line.ServiceCode, out var s) ? new ServiceFacts(s.IsCovered, s.Price, s.Share, s.WaitingDays,
                s.BenefitId is { } benefit ? rooms[benefit] : null,
                authorized.GetValueOrDefault(line.Id) is { LineId: { } agreed } a ? new AuthorizedService(agreed, a.Units!.Value, a.UnitCap!.Value, a.Allowed!.Value) : null,
                s.NeedsAuthorization && authorized.GetValueOrDefault(line.Id)?.LineId is null, s.Part) : null)))], claim.ServiceDate);
    }

    private static Task<List<AuthorizedRow>> AuthorizedAsync(ZubeClaimDbContext database, Guid claimId, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<AuthorizedRow>($"""
            SELECT claim_line_id AS "ClaimLineId", code AS "Code", authorization_id AS "AuthorizationId", choices AS "Choices", line_id AS "LineId", units AS "Units", unit_cap AS "UnitCap", allowed AS "Allowed" FROM app.claim_authorized({claimId})
            """).ToListAsync(cancellationToken);

    private static Task<List<TreatmentAuthorization>> LinkedAsync(ZubeClaimDbContext database, Guid claimId, CancellationToken cancellationToken) =>
        database.Authorizations.AsNoTracking().Where(a => database.ClaimAuthorizations.Any(k => k.ClaimId == claimId && k.AuthorizationId == a.Id && k.EndedAt == null))
            .OrderBy(a => a.CreatedAt).ToListAsync(cancellationToken);

    /// <summary>Each version of a claim is calculated on its own: an old version must not use up a benefit.</summary>
    private static async Task<Dictionary<Guid, LineAllowance>> AllowancesByLineAsync(
        ZubeClaimDbContext database, Claim claim, IReadOnlyList<ClaimLine> lines, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, LineAllowance>();
        foreach (var version in lines.GroupBy(l => l.RevisionId))
        {
            foreach (var allowance in await AllowancesAsync(database, claim, [.. version], cancellationToken))
            {
                result.Add(allowance.Line.Id, allowance);
            }
        }

        return result;
    }

    private static Task<decimal> LimitLeftAsync(ZubeClaimDbContext database, Claim claim, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<decimal>($"SELECT app.claim_limit_left({claim.Id}) AS \"Value\"").SingleAsync(cancellationToken);

    private static Task<Dictionary<Guid, Label>> LabelsAsync(ZubeClaimDbContext database, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<Label>($"""
            SELECT claim_id AS "ClaimId", partner AS "Partner", member_number AS "MemberNumber", plan_name AS "PlanName" FROM app.claim_labels()
            """).ToDictionaryAsync(l => l.ClaimId, cancellationToken);

    /// <summary>The clinic sees "under review" until a large decision has its second approval.</summary>
    internal static ClaimState Shown(ClaimState state, bool toClinic) =>
        toClinic && state is ClaimState.AwaitingSecondApproval ? ClaimState.UnderReview : state;

    private static bool IsOurs(ClaimEvent change, bool weAreTheClinic) => weAreTheClinic ==
        (change.To is ClaimState.Draft or ClaimState.Submitted or ClaimState.Resubmitted or ClaimState.AppealPending or ClaimState.Cancelled);

    private static void RequireSide(Actor actor, ClaimParty? side, ClinicDuties duties = ClinicDuties.InsuranceDesk)
    {
        var role = actor.Organization?.Role;
        if (side is ClaimParty.Provider)
        {
            _ = actor.RequireDuty(duties);
        }

        if (side is ClaimParty.Reviewer && role is not StaffRole.ClaimsReviewer)
        {
            throw new DomainRuleException("This is for the insurer's claims reviewers.");
        }
    }

    private Task<T> AsProviderAsync<T>(Actor actor, Func<ZubeClaimDbContext, Task<T>> work, CancellationToken cancellationToken)
    {
        RequireSide(actor, ClaimParty.Provider);
        return RunAsync(actor, work, cancellationToken);
    }

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Task<T>> work, CancellationToken cancellationToken) =>
        actor is { Organization: { } active, MustSetUpTwoSteps: false }
            ? transactions.RunAsync(actor.UserId, active.Id, work, cancellationToken)
            : throw new DomainRuleException("First finish setting up your account.");
}
