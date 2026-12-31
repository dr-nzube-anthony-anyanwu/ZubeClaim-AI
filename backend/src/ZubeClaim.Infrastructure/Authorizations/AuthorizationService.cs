using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Authorizations;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Settlements;
using ZubeClaim.Infrastructure.Coverage;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Authorizations;

/// <summary>
/// Runs each step in one transaction: lock the request, check, change, write the history and the audit entry. The amounts follow the same
/// rules as a claim. The database sets the benefit aside by itself when a decision is saved (ADR-035).
/// </summary>
public sealed class AuthorizationService(ActorTransaction transactions, AuditTrail audit, TimeProvider clock) : IAuthorizationService
{
    private sealed record Label(Guid AuthorizationId, string Partner, string MemberNumber, string PlanName);
    private sealed record CheckedPerson(Guid InsurerId, Guid MemberId, Guid EnrollmentId, DateOnly ServiceDate);

    // ---------------------------------------------------------------- reading

    public Task<IReadOnlyList<AuthorizationSummary>> ListAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<AuthorizationSummary>>(actor, async database =>
        {
            // Requests without an answer always fit into the 200, however old they are.
            var requests = await database.Authorizations.AsNoTracking()
                .OrderByDescending(a => a.State == AuthorizationState.Requested || a.State == AuthorizationState.UnderReview || a.State == AuthorizationState.NeedsInformation || a.State == AuthorizationState.AwaitingSecondApproval)
                .ThenByDescending(a => a.CreatedAt).Take(200).ToListAsync(cancellationToken);
            var ids = requests.Select(a => a.Id).ToList();
            var used = (await database.ClaimAuthorizations.AsNoTracking().Where(k => ids.Contains(k.AuthorizationId) && k.EndedAt == null)
                .Select(k => k.AuthorizationId).ToListAsync(cancellationToken)).ToHashSet();
            var labels = await LabelsAsync(database, cancellationToken);
            var clocks = await WaitingService.ClocksAsync(database, [.. ids], cancellationToken);
            var treated = (await database.TreatmentNotes.AsNoTracking().Where(n => ids.Contains(n.AuthorizationId) && n.RevokedAt == null).Select(n => n.AuthorizationId).ToListAsync(cancellationToken)).ToHashSet();
            // The insurer sees first what is over its time, the longest wait on top. After that, for everybody, the newest first.
            bool IsLate(TreatmentAuthorization a) => actor.Organization!.Type is OrganizationType.Insurer && a.IsWaiting && a.State is not AuthorizationState.NeedsInformation && clocks.GetValueOrDefault(a.Id) is { IsOver: true };
            return [.. requests.Where(a => labels.ContainsKey(a.Id)).OrderByDescending(IsLate).ThenBy(a => IsLate(a) ? a.CreatedAt : default).ThenByDescending(a => a.CreatedAt)
                .Select(a => Summarize(actor, a, labels[a.Id], used.Contains(a.Id), clocks.GetValueOrDefault(a.Id), treated.Contains(a.Id)))];
        }, cancellationToken);

    public Task<AuthorizationView?> GetAsync(Actor actor, Guid authorizationId, CancellationToken cancellationToken) =>
        RunAsync(actor, async database =>
        {
            var request = await database.Authorizations.AsNoTracking().SingleOrDefaultAsync(a => a.Id == authorizationId, cancellationToken);
            if (request is null || !(await LabelsAsync(database, cancellationToken)).TryGetValue(authorizationId, out var label))
            {
                return null;
            }

            var ours = request.ProviderId == actor.Organization!.Id;
            var lines = await LinesAsync(database, authorizationId, cancellationToken);
            // Only the insurer sees what the plan would allow, and only while it still has to decide.
            var allowances = ours || request.State is not (AuthorizationState.Requested or AuthorizationState.UnderReview or AuthorizationState.NeedsInformation)
                ? []
                : (await AllowancesAsync(database, request, lines, cancellationToken)).ToDictionary(a => a.Line.Id);
            var decisions = await database.AuthorizationDecisions.AsNoTracking().Where(d => d.AuthorizationId == authorizationId).OrderBy(d => d.Round).ToListAsync(cancellationToken);
            var decisionIds = decisions.Select(d => d.Id).ToList();
            var amounts = (await database.AuthorizationDecisionLines.AsNoTracking().Where(l => decisionIds.Contains(l.DecisionId)).ToListAsync(cancellationToken)).ToLookup(l => l.DecisionId);
            var confirmations = await database.AuthorizationConfirmations.AsNoTracking().Where(k => decisionIds.Contains(k.DecisionId)).ToDictionaryAsync(k => k.DecisionId, cancellationToken);
            var history = await database.AuthorizationEvents.AsNoTracking().Where(e => e.AuthorizationId == authorizationId).OrderBy(e => e.AuthorizationVersion).ToListAsync(cancellationToken);
            var claim = await database.ClaimAuthorizations.AsNoTracking().Where(k => k.AuthorizationId == authorizationId && k.EndedAt == null).Select(k => (Guid?)k.ClaimId).SingleOrDefaultAsync(cancellationToken);
            var time = (await WaitingService.ClocksAsync(database, [authorizationId], cancellationToken)).GetValueOrDefault(authorizationId);
            var notes = await database.TreatmentNotes.AsNoTracking().Where(n => n.AuthorizationId == authorizationId).OrderBy(n => n.NotedAt).ToListAsync(cancellationToken);
            var isTreated = notes.Any(n => n.RevokedAt is null);
            var files = await database.AuthorizationFiles.AsNoTracking().Where(f => f.AuthorizationId == authorizationId).OrderBy(f => f.UploadedAt).ToListAsync(cancellationToken);
            // Asking a second reviewer about a withdrawal stays inside the insurer, like a second approval.
            var withdrawal = ours ? null : await database.AuthorizationWithdrawals.AsNoTracking()
                .SingleOrDefaultAsync(w => w.AuthorizationId == authorizationId && w.NeedsSecondPerson && w.Agreed == null, cancellationToken);
            return new AuthorizationView(Summarize(actor, request, label, claim is not null, time, isTreated), label.PlanName, request.Version, request.Reason, request.LateReason, request.ValidFrom,
                claim, ours ? null : await ScalarAsync<decimal>(database, $"SELECT app.authorization_limit_left({authorizationId}) AS \"Value\"", cancellationToken),
                [.. lines.Select(l => new AuthorizationLineView(l.Id, l.ServiceCode, l.Description, l.Quantity, l.UnitPrice, l.Amount, allowances.GetValueOrDefault(l.Id)?.Finding,
                    allowances.GetValueOrDefault(l.Id)?.Most, allowances.GetValueOrDefault(l.Id)?.Suggested, allowances.GetValueOrDefault(l.Id)?.Benefit,
                    l.Eye, allowances.GetValueOrDefault(l.Id)?.Part))],
                [.. decisions.Select(d => new AuthorizationDecisionView(d.Round, d.Outcome, d.Note, d.InsurerPays, d.DecidedAt, !ours && d.NeedsSecondApproval,
                    confirmations.GetValueOrDefault(d.Id)?.Agreed, confirmations.GetValueOrDefault(d.Id)?.Note, d.DecidedBy == actor.UserId,
                    [.. amounts[d.Id].Select(l => new AuthorizedLineView(l.LineId, l.Units, l.Allowed, l.MemberPays, l.InsurerPays))]))],
                // The clinic does not learn that a second reviewer is being asked.
                [.. history.Where(e => !ours || (e.To is not AuthorizationState.AwaitingSecondApproval
                        && (e.From is not AuthorizationState.AwaitingSecondApproval || e.To is not AuthorizationState.UnderReview)))
                    .Select(e => new AuthorizationEventView(e.To, e.Note, ours == IsClinicStep(e.To), e.At))],
                ours ? [] : await OverlapsAsync(database, request, lines, cancellationToken),
                [.. notes.Select(n => new TreatmentNoteView(n.Id, n.Reason, n.TreatedOn, n.NotedAt, n.RevokedAt is not null))],
                [.. files.Select(f => new AuthorizationFileView(f.Id, f.FileName, f.Size, f.Scan, ours && request.IsWaiting && f.Scan is not ScanStatus.Clean))],
                withdrawal is null ? null : new WithdrawalView(withdrawal.Reason, withdrawal.AskedAt, withdrawal.AskedBy == actor.UserId),
                actor.Organization.Role is StaffRole.ClaimsReviewer && AuthorizationWithdrawal.Problem(request, claim is not null, isTreated, BusinessCalendar.Today(clock.GetUtcNow())) is null);
        }, cancellationToken);

    // ---------------------------------------------------------------- the clinic's steps

    public Task<IReadOnlyList<AuthorizableService>> ListServicesAsync(Actor actor, Guid eligibilityCheckId, CancellationToken cancellationToken) =>
        AsProviderAsync<IReadOnlyList<AuthorizableService>>(actor, async database =>
            [.. (await ServicesAsync(database, eligibilityCheckId, cancellationToken)).OrderBy(s => s.Description, StringComparer.Ordinal)], cancellationToken);

    public Task<Guid?> RequestAsync(Actor actor, NewAuthorization request, Guid creationKey, CancellationToken cancellationToken) =>
        AsProviderAsync(actor, async database =>
        {
            var provider = actor.Organization!.Id;
            // The same key again returns the first request. A lock makes two identical ones take turns.
            await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({provider.ToString() + creationKey}, 7))", cancellationToken);
            var existing = await database.Authorizations.AsNoTracking().SingleOrDefaultAsync(a => a.ProviderId == provider && a.CreationKey == creationKey, cancellationToken);
            if (existing is not null)
            {
                return existing.EligibilityCheckId == request.EligibilityCheckId
                    ? existing.Id
                    : throw new ClaimConflictException("This request key was already used for another request.");
            }

            var person = await database.Database.SqlQuery<CheckedPerson>($"""
                SELECT insurer_id AS "InsurerId", member_id AS "MemberId", enrollment_id AS "EnrollmentId", service_date AS "ServiceDate"
                FROM app.claimable_check({request.EligibilityCheckId})
                """).SingleOrDefaultAsync(cancellationToken);
            if (person is null)
            {
                return (Guid?)null;
            }

            if (request.Services.Count is 0 or > AuthorizationLine.Most)
            {
                throw new DomainRuleException($"Choose 1 to {AuthorizationLine.Most} services.");
            }

            var known = (await ServicesAsync(database, request.EligibilityCheckId, cancellationToken)).ToDictionary(s => s.Code);
            if (request.Services.Any(s => !known.ContainsKey(s.ServiceCode))
                || request.Services.Where((one, i) => request.Services.Skip(i + 1).Any(o => o.ServiceCode == one.ServiceCode && o.Eye.Overlaps(one.Eye))).Any())
            {
                throw new DomainRuleException("Choose each service once, or once for the right and once for the left eye, and only services of this plan that need an authorization.");
            }

            if (request.Services.FirstOrDefault(s => known[s.ServiceCode].AsksEye && !s.Eye.IsNamed()) is { } unnamed)
            {
                throw new DomainRuleException($"Say which eye: {unnamed.ServiceCode}. The plan asks for it.");
            }

            var now = clock.GetUtcNow();
            var days = await ScalarAsync<int>(database, $"SELECT app.authorization_days({person.InsurerId}) AS \"Value\"", cancellationToken);
            var time = await WaitingService.ReadTimeAsync(database, person.InsurerId, cancellationToken);
            var added = TreatmentAuthorization.Request(provider, person.InsurerId, person.MemberId, person.EnrollmentId, request.EligibilityCheckId, creationKey,
                person.ServiceDate, request.Reason, request.LateReason, days, actor.UserId, now, request.VisitId, time.Hours, time.LateDays);
            database.Authorizations.Add(added);
            await database.SaveChangesAsync(cancellationToken);
            database.AuthorizationLines.AddRange(request.Services.Select((s, i) =>
                AuthorizationLine.Create(added.Id, i + 1, s.ServiceCode, known[s.ServiceCode].Description, s.Quantity, s.UnitPrice, now, s.Eye)));
            Record(database, actor, added, null, "authorization.requested", null);
            await database.SaveChangesAsync(cancellationToken);
            return added.Id;
        }, cancellationToken);

    public Task<bool> AnswerAsync(Actor actor, Guid authorizationId, int version, string answer, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Provider, authorizationId, version, (database, request) =>
        {
            var note = PlainNote.Require(answer);
            var from = request.State is AuthorizationState.NeedsInformation
                ? request.MoveTo(AuthorizationState.Requested, ClaimParty.Provider)
                : throw new ClaimConflictException("The insurer has no open question.");
            return SaveAsync(database, actor, request, from, "authorization.answered", note, cancellationToken);
        }, cancellationToken);

    public Task<bool> CancelAsync(Actor actor, Guid authorizationId, int version, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Provider, authorizationId, version, async (database, request) =>
        {
            if (await database.ClaimAuthorizations.AnyAsync(k => k.AuthorizationId == authorizationId && k.EndedAt == null, cancellationToken))
            {
                throw new ClaimConflictException("A claim uses this authorization. Remove it from the claim first.");
            }

            await SaveAsync(database, actor, request, request.MoveTo(AuthorizationState.Cancelled, ClaimParty.Provider), "authorization.cancelled", null, cancellationToken);
        }, cancellationToken);

    // ---------------------------------------------------------------- the insurer's steps

    public Task<bool> TakeAsync(Actor actor, Guid authorizationId, int version, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Reviewer, authorizationId, version, async (database, request) =>
        {
            if (!await ScalarAsync<bool>(database, $"SELECT app.may_decide_authorization({authorizationId}) AS \"Value\"", cancellationToken))
            {
                throw new DomainRuleException("Another reviewer must take this: it is about you or your child, you already decided it, or you refused the same service for this person before.");
            }

            var from = request.Take(actor.UserId);
            if (from == request.State)
            {
                audit.Add("authorization.taken", actor.UserId, request.InsurerId, authorizationId);
                await database.SaveChangesAsync(cancellationToken);
                return;
            }

            await SaveAsync(database, actor, request, from, "authorization.taken", null, cancellationToken);
        }, cancellationToken);

    public async Task<bool> ReleaseAsync(Actor actor, Guid authorizationId, int version, CancellationToken cancellationToken)
    {
        if (actor.Organization?.Role is not (StaffRole.InsurerAdmin or StaffRole.ClaimsReviewer))
        {
            throw new DomainRuleException("This is for insurer staff.");
        }

        return await ChangeAsync(actor, null, authorizationId, version, async (database, request) =>
        {
            if (actor.Organization.Role is StaffRole.ClaimsReviewer)
            {
                request.RequireReviewer(actor.UserId);
            }

            request.Release();
            audit.Add("authorization.released", actor.UserId, request.InsurerId, authorizationId);
            await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    public Task<bool> AskAsync(Actor actor, Guid authorizationId, int version, string question, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Reviewer, authorizationId, version, (database, request) =>
        {
            request.RequireReviewer(actor.UserId);
            var note = PlainNote.Require(question);
            return SaveAsync(database, actor, request, request.MoveTo(AuthorizationState.NeedsInformation, ClaimParty.Reviewer),
                "authorization.information_requested", note, cancellationToken);
        }, cancellationToken);

    public Task<bool> DecideAsync(Actor actor, Guid authorizationId, int version, IReadOnlyDictionary<Guid, decimal> amounts, string? note, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Reviewer, authorizationId, version, async (database, request) =>
        {
            request.RequireReviewer(actor.UserId);
            var now = clock.GetUtcNow();
            var allowances = await AllowancesAsync(database, request, await LinesAsync(database, authorizationId, cancellationToken), cancellationToken);
            var round = await database.AuthorizationDecisions.CountAsync(d => d.AuthorizationId == authorizationId, cancellationToken) + 1;
            var limit = await ScalarAsync<decimal>(database, $"SELECT app.second_approval_above({request.InsurerId}) AS \"Value\"", cancellationToken);
            var (decision, lines) = AuthorizationDecision.Make(authorizationId, round, allowances, amounts, note, actor.UserId, now, limit);
            database.AuthorizationDecisions.Add(decision);
            await database.SaveChangesAsync(cancellationToken);
            database.AuthorizationDecisionLines.AddRange(lines); // from here on the database holds the benefit
            await database.SaveChangesAsync(cancellationToken);
            var from = decision switch
            {
                { NeedsSecondApproval: true } => request.MoveTo(AuthorizationState.AwaitingSecondApproval, ClaimParty.Reviewer),
                { Outcome: AuthorizationState.Refused } => request.MoveTo(AuthorizationState.Refused, ClaimParty.Reviewer),
                _ => request.Approve(decision.Outcome, await TermAsync(database, request, now, cancellationToken)),
            };
            await SaveAsync(database, actor, request, from, "authorization.decided", decision.NeedsSecondApproval ? null : decision.Note, cancellationToken);
        }, cancellationToken);

    public Task<bool> ConfirmAsync(Actor actor, Guid authorizationId, int version, bool agreed, string? note, CancellationToken cancellationToken) =>
        ChangeAsync(actor, ClaimParty.Reviewer, authorizationId, version, async (database, request) =>
        {
            if (request.State is not AuthorizationState.AwaitingSecondApproval)
            {
                throw new ClaimConflictException("This request is not waiting for a second approval.");
            }

            var now = clock.GetUtcNow();
            var decision = await database.AuthorizationDecisions.AsNoTracking().Where(d => d.AuthorizationId == authorizationId).OrderByDescending(d => d.Round).FirstAsync(cancellationToken);
            if (!await ScalarAsync<bool>(database, $"SELECT app.may_confirm_authorization({decision.Id}) AS \"Value\"", cancellationToken))
            {
                throw new DomainRuleException("Another reviewer must confirm this decision.");
            }

            database.AuthorizationConfirmations.Add(AuthorizationConfirmation.Create(decision, agreed, note, actor.UserId, now));
            await database.SaveChangesAsync(cancellationToken);
            var from = agreed
                ? request.Approve(decision.Outcome, await TermAsync(database, request, now, cancellationToken))
                : request.MoveTo(AuthorizationState.UnderReview, ClaimParty.Reviewer);
            await SaveAsync(database, actor, request, from, agreed ? "authorization.confirmed" : "authorization.returned", agreed ? decision.Note : null, cancellationToken);
        }, cancellationToken);

    // ---------------------------------------------------------------- the insurer's setting

    public Task<int> GetValidDaysAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync(actor, database => ScalarAsync<int>(database, $"SELECT app.authorization_days({actor.Organization!.Id}) AS \"Value\"", cancellationToken), cancellationToken);

    public async Task SetValidDaysAsync(Actor actor, int days, CancellationToken cancellationToken)
    {
        if (actor.Organization?.Role is not StaffRole.InsurerAdmin)
        {
            throw new DomainRuleException("Only the insurer's administrator can change this.");
        }

        var insurer = actor.Organization.Id;
        await RunAsync(actor, async database =>
        {
            var before = await ScalarAsync<int>(database, $"SELECT app.authorization_days({insurer}) AS \"Value\"", cancellationToken);
            if (await database.InsurerSettings.SingleOrDefaultAsync(s => s.InsurerId == insurer, cancellationToken) is { } settings)
            {
                settings.ChangeDays(days);
            }
            else
            {
                database.InsurerSettings.Add(InsurerSettings.Create(insurer, authorizationDays: days));
            }

            audit.Add("settings.authorization_days_changed", actor.UserId, insurer, insurer, detail: string.Create(CultureInfo.InvariantCulture, $"{before} days to {days} days"));
            return await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    // ---------------------------------------------------------------- shared

    private static async Task<IReadOnlyList<LineAllowance>> AllowancesAsync(ZubeClaimDbContext database, TreatmentAuthorization request, IReadOnlyList<AuthorizationLine> lines,
        CancellationToken cancellationToken)
    {
        var enrollment = await database.Enrollments.AsNoTracking().SingleAsync(e => e.Id == request.EnrollmentId, cancellationToken);
        var version = await database.PlanVersions.AsNoTracking().SingleAsync(v => v.Id == enrollment.PlanVersionId, cancellationToken);
        var contract = await database.Contracts.AsNoTracking().FirstOrDefaultAsync(c => c.ProviderId == request.ProviderId
            && c.StartsOn <= request.TreatmentDate && (c.EndsOn == null || c.EndsOn >= request.TreatmentDate), cancellationToken);
        var first = await ScalarAsync<DateOnly>(database, $"SELECT app.first_enrolled_on({enrollment.Id}) AS \"Value\"", cancellationToken);
        var services = await database.PlanServices.AsNoTracking().Where(s => s.PlanVersionId == version.Id).ToDictionaryAsync(s => s.Code, cancellationToken);
        var names = await database.PlanBenefits.AsNoTracking().Where(b => b.PlanVersionId == version.Id).ToDictionaryAsync(b => b.Id, b => b.Name, cancellationToken);
        var rooms = (await database.Database.SqlQuery<RoomRow>(
                $"SELECT benefit_id AS \"BenefitId\", units_left AS \"UnitsLeft\", amount_left AS \"AmountLeft\", frames_left AS \"FramesLeft\", lenses_left AS \"LensesLeft\", larger_id AS \"LargerId\", larger AS \"Larger\", larger_left AS \"LargerLeft\" FROM app.authorization_room({request.Id})").ToListAsync(cancellationToken))
            .ToDictionary(r => r.BenefitId, r => r.ToRoom(names[r.BenefitId]));
        return LineAllowance.WorkAll([.. lines.Select(line => ((IPricedLine)line, new CoverageFacts(
            contract is null ? null : new DatePeriod(contract.StartsOn, contract.EndsOn),
            new EnrollmentFacts(new DatePeriod(enrollment.StartsOn, enrollment.EndsOn), first, version.Period),
            services.TryGetValue(line.ServiceCode, out var s) ? new ServiceFacts(s.IsCovered, s.Price, s.Share, s.WaitingDays, s.BenefitId is { } benefit ? rooms[benefit] : null, Part: s.Part) : null)))],
            request.TreatmentDate, isClaim: false);
    }

    /// <summary>Other open or approved requests for the same person within 30 days: the same service for an eye that overlaps, or glasses and their parts.</summary>
    private static async Task<IReadOnlyList<AuthorizationOverlap>> OverlapsAsync(ZubeClaimDbContext database, TreatmentAuthorization request, IReadOnlyList<AuthorizationLine> lines,
        CancellationToken cancellationToken)
    {
        var (from, to) = (request.TreatmentDate.AddDays(-30), request.TreatmentDate.AddDays(30));
        var others = await (from a in database.Authorizations.AsNoTracking()
                            join l in database.AuthorizationLines on a.Id equals l.AuthorizationId
                            join e in database.Enrollments on a.EnrollmentId equals e.Id
                            join s in database.PlanServices on new { e.PlanVersionId, Code = l.ServiceCode } equals new { s.PlanVersionId, s.Code }
                            where a.MemberId == request.MemberId && a.TreatmentDate >= @from && a.TreatmentDate <= to
                                && a.State != AuthorizationState.Refused && a.State != AuthorizationState.Cancelled && a.State != AuthorizationState.Withdrawn
                            select new { a.Id, a.TreatmentDate, l.ServiceCode, l.Eye, s.Part }).ToListAsync(cancellationToken);
        var mine = others.Where(o => o.Id == request.Id).ToList();
        static bool Glasses(GlassesPart one, GlassesPart other) => one is GlassesPart.CompleteGlasses && other is GlassesPart.Frame or GlassesPart.Lens;
        var elsewhere = from m in mine
                        from o in others
                        where o.Id != request.Id && ((o.ServiceCode == m.ServiceCode && o.Eye.Overlaps(m.Eye)) || Glasses(o.Part, m.Part) || Glasses(m.Part, o.Part))
                        select new AuthorizationOverlap(m.ServiceCode, o.Id, o.TreatmentDate);
        var within = mine.Where(m => mine.Any(o => Glasses(m.Part, o.Part))).Select(m => new AuthorizationOverlap(m.ServiceCode, null, null));
        return [.. within.Concat(elsewhere).Distinct()];
    }

    private static async Task<AuthorizationTerm> TermAsync(ZubeClaimDbContext database, TreatmentAuthorization request, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var days = await ScalarAsync<int>(database, $"SELECT app.authorization_days({request.InsurerId}) AS \"Value\"", cancellationToken);
        var enrolledUntil = await database.Enrollments.Where(e => e.Id == request.EnrollmentId).Select(e => e.EndsOn).SingleAsync(cancellationToken);
        return AuthorizationTerm.Work(BusinessCalendar.Today(request.CreatedAt), request.TreatmentDate, request.LateReason is not null, BusinessCalendar.Today(now), days, enrolledUntil);
    }

    private AuthorizationSummary Summarize(Actor actor, TreatmentAuthorization a, Label label, bool isUsed, AnswerClock? time, bool isTreated) => new(a.Id, label.Partner, label.MemberNumber, a.TreatmentDate,
        a.ProviderId == actor.Organization!.Id && a.State is AuthorizationState.AwaitingSecondApproval ? AuthorizationState.UnderReview : a.State, a.LateReason is not null,
        a.Code, a.ValidUntil, a.HeldUntil, a.IsApproved && !isUsed && a.HeldUntil < BusinessCalendar.Today(clock.GetUtcNow()), isUsed, a.AssignedTo == actor.UserId, a.CreatedAt, time, isTreated);

    private static Task<List<AuthorizationLine>> LinesAsync(ZubeClaimDbContext database, Guid authorizationId, CancellationToken cancellationToken) =>
        database.AuthorizationLines.AsNoTracking().Where(l => l.AuthorizationId == authorizationId).OrderBy(l => l.Position).ToListAsync(cancellationToken);

    private static Task<List<AuthorizableService>> ServicesAsync(ZubeClaimDbContext database, Guid checkId, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<AuthorizableService>(
            $"SELECT code AS \"Code\", description AS \"Description\", price AS \"Price\", asks_eye AS \"AsksEye\" FROM app.authorizable_services({checkId})").ToListAsync(cancellationToken);

    private static Task<Dictionary<Guid, Label>> LabelsAsync(ZubeClaimDbContext database, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<Label>($"""
            SELECT authorization_id AS "AuthorizationId", partner AS "Partner", member_number AS "MemberNumber", plan_name AS "PlanName" FROM app.authorization_labels()
            """).ToDictionaryAsync(l => l.AuthorizationId, cancellationToken);

    private static Task<T> ScalarAsync<T>(ZubeClaimDbContext database, FormattableString sql, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<T>(sql).SingleAsync(cancellationToken);

    private static bool IsClinicStep(AuthorizationState to) => to is AuthorizationState.Requested or AuthorizationState.Cancelled;

    private async Task SaveAsync(ZubeClaimDbContext database, Actor actor, TreatmentAuthorization request, AuthorizationState from, string action, string? note,
        CancellationToken cancellationToken)
    {
        Record(database, actor, request, from, action, note);
        await database.SaveChangesAsync(cancellationToken);
    }

    private void Record(ZubeClaimDbContext database, Actor actor, TreatmentAuthorization request, AuthorizationState? from, string action, string? note)
    {
        var now = clock.GetUtcNow();
        database.AuthorizationEvents.Add(AuthorizationEvent.Record(request, from, actor.UserId, note, now));
        audit.Add(action, actor.UserId, actor.Organization!.Id, request.Id);
        // Nobody outside the insurer hears about its internal steps, and "taken" is not news.
        if (request.State is AuthorizationState.Requested or AuthorizationState.NeedsInformation or AuthorizationState.Approved or AuthorizationState.PartiallyApproved
            or AuthorizationState.Refused or AuthorizationState.Cancelled)
        {
            database.Notices.Add(Notice.Create(request.ProviderId == actor.Organization.Id ? request.InsurerId : request.ProviderId, request, now));
        }
    }

    private async Task<bool> ChangeAsync(Actor actor, ClaimParty? side, Guid authorizationId, int version, Func<ZubeClaimDbContext, TreatmentAuthorization, Task> work,
        CancellationToken cancellationToken)
    {
        RequireSide(actor, side);
        return await RunAsync(actor, async database =>
        {
            var request = await database.Authorizations.FromSql($"SELECT * FROM app.authorizations WHERE id = {authorizationId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken);
            if (request is null)
            {
                return false;
            }

            request.RequireVersion(version);
            await work(database, request);
            return true;
        }, cancellationToken);
    }

    private static void RequireSide(Actor actor, ClaimParty? side)
    {
        var role = actor.Organization?.Role;
        if (side is ClaimParty.Provider)
        {
            _ = actor.RequireDuty(ClinicDuties.InsuranceDesk);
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
