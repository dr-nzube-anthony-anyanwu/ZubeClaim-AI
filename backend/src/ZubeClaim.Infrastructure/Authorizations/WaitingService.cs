using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Authorizations;
using ZubeClaim.Application.Claims;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Authorizations;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Settlements;
using ZubeClaim.Infrastructure.Claims;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Authorizations;

/// <summary>
/// Notes about treatment without an answer, files on a request, and withdrawing an approval (ADR-042). Every step locks the request first.
/// The database checks all of it again.
/// </summary>
public sealed class WaitingService(ActorTransaction transactions, AuditTrail audit, ProtectedFiles files, TimeProvider clock) : IWaitingService
{
    private sealed record ClockRow(Guid Id, int Hours, DateTimeOffset? DueAt, int? RemainingMinutes, bool IsOver, int Pauses, bool IsAnswered);

    // ---------------------------------------------------------------- treated without an answer

    public Task<bool> NoteTreatedAsync(Actor actor, Guid authorizationId, TreatedReason reason, DateOnly treatedOn, CancellationToken cancellationToken) =>
        AsClinicAsync(actor, authorizationId, async (database, request) =>
        {
            if (await database.TreatmentNotes.AnyAsync(n => n.AuthorizationId == authorizationId && n.RevokedAt == null, cancellationToken))
            {
                throw new ClaimConflictException("Treatment is already noted for this request.");
            }

            var time = (await ClocksAsync(database, [authorizationId], cancellationToken)).GetValueOrDefault(authorizationId);
            database.TreatmentNotes.Add(TreatmentNote.Create(request, reason, treatedOn, time?.IsOver ?? false, actor.UserId, clock.GetUtcNow()));
            audit.Add("authorization.treated_without_answer", actor.UserId, request.ProviderId, authorizationId);
            await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    public async Task<bool> RevokeNoteAsync(Actor actor, Guid authorizationId, Guid noteId, CancellationToken cancellationToken)
    {
        var found = false;
        await AsClinicAsync(actor, authorizationId, async (database, request) =>
        {
            if (await database.TreatmentNotes.SingleOrDefaultAsync(n => n.Id == noteId && n.AuthorizationId == authorizationId, cancellationToken) is { } note)
            {
                note.Revoke(actor.UserId, clock.GetUtcNow());
                audit.Add("authorization.treatment_note_revoked", actor.UserId, request.ProviderId, authorizationId);
                await database.SaveChangesAsync(cancellationToken);
                found = true;
            }
        }, cancellationToken);
        return found;
    }

    // ---------------------------------------------------------------- files

    public async Task<AuthorizationFileView?> AddFileAsync(Actor actor, Guid authorizationId, string fileName, byte[] content, CancellationToken cancellationToken)
    {
        var kind = ProtectedFiles.Recognize(content);
        AuthorizationFile? file = null;
        var stored = false;
        try
        {
            var found = await AsClinicAsync(actor, authorizationId, async (database, request) =>
            {
                request.FilesChanged();
                if (await database.AuthorizationFiles.CountAsync(f => f.AuthorizationId == authorizationId, cancellationToken) >= AuthorizationFile.Most)
                {
                    throw new DomainRuleException($"A request can have at most {AuthorizationFile.Most} files.");
                }

                file = AuthorizationFile.Create(authorizationId, fileName, kind, content.Length, SHA256.HashData(content), actor.UserId, clock.GetUtcNow());
                database.AuthorizationFiles.Add(file);
                audit.Add("document.uploaded", actor.UserId, request.ProviderId, file.Id);
                await database.SaveChangesAsync(cancellationToken);
                await files.SaveAsync(file.Id, content, cancellationToken);
                stored = true;
            }, cancellationToken);
            if (!found)
            {
                return null;
            }
        }
        catch when (stored)
        {
            files.Delete(file!.Id); // the record was not saved, so the file must not stay
            throw;
        }

        var scan = await ScanFileAsync(actor, authorizationId, file!.Id, cancellationToken) ?? ScanStatus.Waiting;
        return new AuthorizationFileView(file.Id, file.FileName, file.Size, scan, scan is not ScanStatus.Clean);
    }

    public async Task<ScanStatus?> ScanFileAsync(Actor actor, Guid authorizationId, Guid fileId, CancellationToken cancellationToken)
    {
        var clinic = actor.RequireDuty(ClinicDuties.InsuranceDesk);
        var waiting = await RunAsync(actor, database => database.AuthorizationFiles.AsNoTracking()
            .SingleOrDefaultAsync(f => f.Id == fileId && f.AuthorizationId == authorizationId, cancellationToken), cancellationToken);
        if (waiting is null || waiting.Scan is not ScanStatus.Waiting)
        {
            return waiting?.Scan;
        }

        // The scan can take a while, so it happens outside any database transaction.
        var result = await files.ScanAsync(fileId, waiting.Sha256, cancellationToken);
        if (result is ScanStatus.Waiting)
        {
            return result;
        }

        var saved = await RunAsync(actor, async database =>
        {
            var file = await database.AuthorizationFiles.SingleOrDefaultAsync(f => f.Id == fileId, cancellationToken);
            if (file is null || file.Scan is not ScanStatus.Waiting)
            {
                return file?.Scan;
            }

            file.Record(result, clock.GetUtcNow());
            audit.Add(result is ScanStatus.Clean ? "document.clean" : "document.infected", actor.UserId, clinic.Id, fileId, result is ScanStatus.Clean);
            await database.SaveChangesAsync(cancellationToken);
            return file.Scan;
        }, cancellationToken);
        if (saved is ScanStatus.Infected)
        {
            files.Delete(fileId);
        }

        return saved;
    }

    public async Task<bool> RemoveFileAsync(Actor actor, Guid authorizationId, Guid fileId, CancellationToken cancellationToken)
    {
        var removed = false;
        await AsClinicAsync(actor, authorizationId, async (database, request) =>
        {
            if (await database.AuthorizationFiles.SingleOrDefaultAsync(f => f.Id == fileId && f.AuthorizationId == authorizationId, cancellationToken) is { } file)
            {
                if (file.Scan is ScanStatus.Clean)
                {
                    throw new DomainRuleException("The insurer may have read this file, so it stays.");
                }

                request.FilesChanged();
                database.AuthorizationFiles.Remove(file);
                audit.Add("document.removed", actor.UserId, request.ProviderId, fileId);
                await database.SaveChangesAsync(cancellationToken);
                removed = true;
            }
        }, cancellationToken);
        if (removed)
        {
            files.Delete(fileId);
        }

        return removed;
    }

    public async Task<DocumentContent?> OpenFileAsync(Actor actor, Guid authorizationId, Guid fileId, CancellationToken cancellationToken)
    {
        var file = await RunAsync(actor, async database =>
        {
            var found = await database.AuthorizationFiles.AsNoTracking()
                .SingleOrDefaultAsync(f => f.Id == fileId && f.AuthorizationId == authorizationId && f.Scan == ScanStatus.Clean, cancellationToken);
            if (found is not null)
            {
                audit.Add("document.opened", actor.UserId, actor.Organization!.Id, fileId);
                await database.SaveChangesAsync(cancellationToken);
            }

            return found;
        }, cancellationToken);
        return file is not null && await files.OpenAsync(fileId, file.Sha256, cancellationToken) is { } content
            ? new DocumentContent(file.FileName, file.ContentType, content)
            : null;
    }

    // ---------------------------------------------------------------- withdrawing an approval

    public async Task<bool?> WithdrawAsync(Actor actor, Guid authorizationId, int version, string reason, CancellationToken cancellationToken)
    {
        bool? done = null;
        await AsReviewerAsync(actor, authorizationId, version, async (database, request) =>
        {
            await RequireWithdrawableAsync(database, request, cancellationToken);
            if (await database.AuthorizationWithdrawals.AnyAsync(w => w.AuthorizationId == authorizationId && w.NeedsSecondPerson && w.Agreed == null, cancellationToken))
            {
                throw new ClaimConflictException("Somebody already asked to withdraw this. A second reviewer must answer.");
            }

            var twoPeople = await database.AuthorizationDecisions.Where(d => d.AuthorizationId == authorizationId).OrderByDescending(d => d.Round)
                .Select(d => d.NeedsSecondApproval).FirstAsync(cancellationToken);
            var withdrawal = AuthorizationWithdrawal.Create(request, reason, twoPeople, actor.UserId, clock.GetUtcNow());
            database.AuthorizationWithdrawals.Add(withdrawal);
            audit.Add("authorization.withdrawal_asked", actor.UserId, request.InsurerId, authorizationId);
            await database.SaveChangesAsync(cancellationToken);
            if (!twoPeople)
            {
                await EndAsync(database, actor, request, withdrawal, cancellationToken);
            }

            done = !twoPeople;
        }, cancellationToken);
        return done;
    }

    public Task<bool> AnswerWithdrawalAsync(Actor actor, Guid authorizationId, int version, bool agreed, CancellationToken cancellationToken) =>
        AsReviewerAsync(actor, authorizationId, version, async (database, request) =>
        {
            var withdrawal = await database.AuthorizationWithdrawals.SingleOrDefaultAsync(w => w.AuthorizationId == authorizationId && w.NeedsSecondPerson && w.Agreed == null, cancellationToken)
                ?? throw new ClaimConflictException("Nobody is asked to agree right now.");
            if (agreed)
            {
                await RequireWithdrawableAsync(database, request, cancellationToken);
            }

            withdrawal.Answer(agreed, actor.UserId, clock.GetUtcNow());
            if (!agreed)
            {
                audit.Add("authorization.withdrawal_declined", actor.UserId, request.InsurerId, authorizationId);
            }

            await database.SaveChangesAsync(cancellationToken);
            if (agreed)
            {
                await EndAsync(database, actor, request, withdrawal, cancellationToken);
            }
        }, cancellationToken);

    private async Task EndAsync(ZubeClaimDbContext database, Actor actor, TreatmentAuthorization request, AuthorizationWithdrawal withdrawal, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var from = request.MoveTo(AuthorizationState.Withdrawn, ClaimParty.Reviewer); // the database gives the benefit back
        database.AuthorizationEvents.Add(AuthorizationEvent.Record(request, from, actor.UserId, withdrawal.Reason, now));
        audit.Add("authorization.withdrawn", actor.UserId, request.InsurerId, request.Id);
        database.Notices.Add(Notice.Create(request.ProviderId, request, now));
        await database.SaveChangesAsync(cancellationToken);
    }

    private async Task RequireWithdrawableAsync(ZubeClaimDbContext database, TreatmentAuthorization request, CancellationToken cancellationToken)
    {
        if (!await database.Database.SqlQuery<bool>($"SELECT app.may_withdraw({request.Id}) AS \"Value\"").SingleAsync(cancellationToken))
        {
            throw new DomainRuleException("This is about you or your child. Another reviewer must do it.");
        }

        var isUsed = await database.ClaimAuthorizations.AnyAsync(k => k.AuthorizationId == request.Id && k.EndedAt == null, cancellationToken);
        var isTreated = await database.TreatmentNotes.AnyAsync(n => n.AuthorizationId == request.Id && n.RevokedAt == null, cancellationToken);
        if (AuthorizationWithdrawal.Problem(request, isUsed, isTreated, BusinessCalendar.Today(clock.GetUtcNow())) is { } problem)
        {
            throw new ClaimConflictException(problem);
        }
    }

    // ---------------------------------------------------------------- the insurer's settings

    public Task<AnswerTimeView> GetAnswerTimeAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync(actor, database => ReadTimeAsync(database, actor.Organization!.Id, cancellationToken), cancellationToken);

    public async Task SetAnswerTimeAsync(Actor actor, int hours, int lateDays, CancellationToken cancellationToken)
    {
        if (actor.Organization?.Role is not StaffRole.InsurerAdmin)
        {
            throw new DomainRuleException("Only the insurer's administrator can change this.");
        }

        var insurer = actor.Organization.Id;
        await RunAsync(actor, async database =>
        {
            var before = await ReadTimeAsync(database, insurer, cancellationToken);
            if (await database.InsurerSettings.SingleOrDefaultAsync(s => s.InsurerId == insurer, cancellationToken) is not { } settings)
            {
                settings = InsurerSettings.Create(insurer);
                database.InsurerSettings.Add(settings);
            }

            settings.ChangeAnswerTime(hours, lateDays);
            audit.Add("settings.answer_time_changed", actor.UserId, insurer, insurer,
                detail: string.Create(CultureInfo.InvariantCulture, $"{before.Hours} hours, {before.LateDays} days to {hours} hours, {lateDays} days"));
            return await database.SaveChangesAsync(cancellationToken);
        }, cancellationToken);
    }

    // ---------------------------------------------------------------- shared

    /// <summary>Calculated by the database for every page, so all of them show the same time.</summary>
    internal static async Task<Dictionary<Guid, AnswerClock>> ClocksAsync(ZubeClaimDbContext database, Guid[] ids, CancellationToken cancellationToken) =>
        (await database.Database.SqlQuery<ClockRow>($"""
            SELECT id AS "Id", hours AS "Hours", due_at AS "DueAt", remaining_minutes AS "RemainingMinutes", is_over AS "IsOver", pauses AS "Pauses", is_answered AS "IsAnswered" FROM app.answer_clocks({ids})
            """).ToListAsync(cancellationToken)).ToDictionary(c => c.Id, c => new AnswerClock(c.Hours, c.DueAt, c.RemainingMinutes, c.IsOver, c.Pauses, c.IsAnswered));

    internal static async Task<AnswerTimeView> ReadTimeAsync(ZubeClaimDbContext database, Guid insurer, CancellationToken cancellationToken) =>
        await database.Database.SqlQuery<AnswerTimeView>($"SELECT app.answer_hours({insurer}) AS \"Hours\", app.late_days({insurer}) AS \"LateDays\"").SingleAsync(cancellationToken);

    private Task<bool> AsClinicAsync(Actor actor, Guid authorizationId, Func<ZubeClaimDbContext, TreatmentAuthorization, Task> work, CancellationToken cancellationToken)
    {
        _ = actor.RequireDuty(ClinicDuties.InsuranceDesk);
        return LockedAsync(actor, authorizationId, null, work, cancellationToken);
    }

    private Task<bool> AsReviewerAsync(Actor actor, Guid authorizationId, int version, Func<ZubeClaimDbContext, TreatmentAuthorization, Task> work, CancellationToken cancellationToken) =>
        actor.Organization?.Role is StaffRole.ClaimsReviewer
            ? LockedAsync(actor, authorizationId, version, work, cancellationToken)
            : throw new DomainRuleException("This is for the insurer's claims reviewers.");

    private Task<bool> LockedAsync(Actor actor, Guid authorizationId, int? version, Func<ZubeClaimDbContext, TreatmentAuthorization, Task> work, CancellationToken cancellationToken) =>
        RunAsync(actor, async database =>
        {
            if (await database.Authorizations.FromSql($"SELECT * FROM app.authorizations WHERE id = {authorizationId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken) is not { } request)
            {
                return false;
            }

            if (version is { } seen)
            {
                request.RequireVersion(seen);
            }

            await work(database, request);
            return true;
        }, cancellationToken);

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Task<T>> work, CancellationToken cancellationToken) =>
        actor is { Organization: { } active, MustSetUpTwoSteps: false }
            ? transactions.RunAsync(actor.UserId, active.Id, work, cancellationToken)
            : throw new DomainRuleException("First finish setting up your account.");
}
