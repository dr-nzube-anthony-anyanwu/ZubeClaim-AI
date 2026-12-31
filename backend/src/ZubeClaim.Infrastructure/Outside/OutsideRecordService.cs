using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Claims;
using ZubeClaim.Application.Outside;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Outside;
using ZubeClaim.Infrastructure.Claims;
using ZubeClaim.Infrastructure.Persistence;
using ServiceLine = ZubeClaim.Domain.Outside.OutsideService;

namespace ZubeClaim.Infrastructure.Outside;

/// <summary>
/// Keeps what a clinic wrote down about insurers outside ZubeClaim. Each step locks the record first. The database checks the same
/// rules again and writes the history itself.
/// </summary>
public sealed class OutsideRecordService(ActorTransaction transactions, AuditTrail audit, ProtectedFiles files, TimeProvider clock) : IOutsideService
{
    private sealed record PersonRow(Guid Id, string Name);

    // ---------------------------------------------------------------- the clinic's own list of insurers

    public Task<IReadOnlyList<OutsideInsurerView>> ListInsurersAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<OutsideInsurerView>>(actor, async (database, _) => await database.OutsideInsurers.AsNoTracking().Where(i => i.ClosedAt == null)
            .OrderBy(i => i.Name).Select(i => new OutsideInsurerView(i.Id, i.Name)).ToListAsync(cancellationToken), cancellationToken);

    public Task<Guid> AddInsurerAsync(Actor actor, string name, CancellationToken cancellationToken)
    {
        RequireAdministrator(actor);
        return RunAsync(actor, async (database, clinic) =>
        {
            var insurer = OutsideInsurer.Create(clinic, name, actor.UserId, clock.GetUtcNow());
            await RequireNotOnZubeClaimAsync(database, insurer.Name, cancellationToken);
            await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({clinic.ToString()}, 9))", cancellationToken);
            var names = await database.OutsideInsurers.Where(i => i.ClosedAt == null).Select(i => i.Name).ToListAsync(cancellationToken);
            if (names.Contains(insurer.Name, StringComparer.OrdinalIgnoreCase))
            {
                throw new DomainRuleException("This insurer is already in your list.");
            }

            database.OutsideInsurers.Add(insurer);
            audit.Add("outside.insurer_added", actor.UserId, clinic, insurer.Id);
            await database.SaveChangesAsync(cancellationToken);
            return insurer.Id;
        }, cancellationToken);
    }

    public Task<bool> CloseInsurerAsync(Actor actor, Guid insurerId, CancellationToken cancellationToken)
    {
        RequireAdministrator(actor);
        return RunAsync(actor, async (database, clinic) =>
        {
            if (await database.OutsideInsurers.SingleOrDefaultAsync(i => i.Id == insurerId, cancellationToken) is not { } insurer)
            {
                return false;
            }

            if (insurer.ClosedAt is null)
            {
                insurer.Close(clock.GetUtcNow());
                audit.Add("outside.insurer_closed", actor.UserId, clinic, insurer.Id);
                await database.SaveChangesAsync(cancellationToken);
            }

            return true;
        }, cancellationToken);
    }

    // ---------------------------------------------------------------- reading

    public Task<IReadOnlyList<OutsideSummary>> ListAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<OutsideSummary>>(actor, async (database, _) =>
        {
            var records = await database.OutsideRecords.AsNoTracking().OrderByDescending(r => r.RecordedAt).Take(200).ToListAsync(cancellationToken);
            var ids = records.Select(r => r.Id).ToList();
            var proofs = (await database.OutsideFiles.AsNoTracking().Where(f => ids.Contains(f.RecordId)).ToListAsync(cancellationToken)).ToLookup(f => f.RecordId);
            var names = await database.OutsideInsurers.AsNoTracking().ToDictionaryAsync(i => i.Id, i => i.Name, cancellationToken);
            return [.. records.Select(r => Summarize(r, names[r.InsurerId], [.. proofs[r.Id]], actor.UserId))];
        }, cancellationToken);

    public Task<OutsideView?> GetAsync(Actor actor, Guid recordId, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, _) =>
        {
            if (await database.OutsideRecords.AsNoTracking().SingleOrDefaultAsync(r => r.Id == recordId, cancellationToken) is not { } record)
            {
                return null;
            }

            var insurer = await database.OutsideInsurers.AsNoTracking().SingleAsync(i => i.Id == record.InsurerId, cancellationToken);
            var services = await database.OutsideServices.AsNoTracking().Where(s => s.RecordId == recordId).OrderBy(s => s.Position).ToListAsync(cancellationToken);
            var proofs = await database.OutsideFiles.AsNoTracking().Where(f => f.RecordId == recordId).OrderBy(f => f.UploadedAt).ToListAsync(cancellationToken);
            var history = await database.OutsideEvents.AsNoTracking().Where(e => e.RecordId == recordId).OrderBy(e => e.RecordVersion).ToListAsync(cancellationToken);
            var people = await database.Database.SqlQuery<PersonRow>($"SELECT id AS \"Id\", name AS \"Name\" FROM app.outside_people({recordId})")
                .ToDictionaryAsync(p => p.Id, p => p.Name, cancellationToken);
            string Who(Guid id) => people.GetValueOrDefault(id) ?? "Someone who left";
            return new OutsideView(Summarize(record, insurer.Name, proofs, actor.UserId), record.AnsweredBy, record.AnsweredAt, record.Reference, Who(record.RecordedBy), record.Reason,
                record.Version, record.CanTakeFiles, [.. services.Select(s => new OutsideServiceView(s.Description, s.Quantity, s.Eye))],
                [.. proofs.Select(f => View(f, record))],
                [.. history.Select(e => new OutsideEventView(e.State, e.How, e.SpokeTo, e.SpokeAt, e.Reason, Who(e.ActorId), e.At))]);
        }, cancellationToken);

    // ---------------------------------------------------------------- the clinic's steps

    public Task<Guid?> RecordAsync(Actor actor, Guid insurerId, Guid creationKey, OutsideFacts facts, IReadOnlyList<NewOutsideService> services, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, clinic) =>
        {
            if (creationKey == Guid.Empty)
            {
                throw new DomainRuleException("The request has no key. Reload the page and try again.");
            }

            await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({clinic.ToString() + creationKey}, 10))", cancellationToken);
            if (await database.OutsideRecords.AsNoTracking().SingleOrDefaultAsync(r => r.CreationKey == creationKey, cancellationToken) is { } same)
            {
                return same.Id;
            }

            if (await database.OutsideInsurers.AsNoTracking().SingleOrDefaultAsync(i => i.Id == insurerId, cancellationToken) is not { } insurer)
            {
                return (Guid?)null;
            }

            await RequireNotOnZubeClaimAsync(database, insurer.Name, cancellationToken);
            var now = clock.GetUtcNow();
            var record = OutsideRecord.Create(insurer, creationKey, facts, services.Count, actor.UserId, now);
            database.OutsideRecords.Add(record);
            await database.SaveChangesAsync(cancellationToken);
            database.OutsideServices.AddRange(services.Select((s, i) => ServiceLine.Create(record.Id, i + 1, s.Description, s.Quantity, s.Eye, now)));
            audit.Add("outside.recorded", actor.UserId, clinic, record.Id);
            await database.SaveChangesAsync(cancellationToken);
            return record.Id;
        }, cancellationToken);

    public Task<bool> CheckAsync(Actor actor, Guid recordId, int version, OutsideCheck how, string? spokeTo, DateTimeOffset? spokeAt, CancellationToken cancellationToken) =>
        ChangeAsync(actor, recordId, version, "outside.checked", async (database, record) =>
        {
            var proofs = await database.OutsideFiles.AsNoTracking().Where(f => f.RecordId == recordId).ToListAsync(cancellationToken);
            record.Check(how, spokeTo, spokeAt, proofs.Any(f => f.Scan is ScanStatus.Clean), proofs.Any(f => f.UploadedBy == actor.UserId), actor.UserId, clock.GetUtcNow());
        }, cancellationToken);

    public Task<bool> DoubtAsync(Actor actor, Guid recordId, int version, string reason, CancellationToken cancellationToken) =>
        ChangeAsync(actor, recordId, version, "outside.doubted", (_, record) =>
        {
            record.Doubt(reason);
            return Task.CompletedTask;
        }, cancellationToken);

    public Task<bool> EndAsync(Actor actor, Guid recordId, int version, string reason, CancellationToken cancellationToken) =>
        ChangeAsync(actor, recordId, version, "outside.ended", (_, record) =>
        {
            record.End(reason);
            return Task.CompletedTask;
        }, cancellationToken);

    // ---------------------------------------------------------------- proof

    public async Task<OutsideFileView?> AddFileAsync(Actor actor, Guid recordId, string fileName, byte[] content, CancellationToken cancellationToken)
    {
        var kind = ProtectedFiles.Recognize(content);
        OutsideFile? file = null;
        var stored = false;
        try
        {
            var found = await ChangeAsync(actor, recordId, null, "document.uploaded", async (database, record) =>
            {
                if (await database.OutsideFiles.CountAsync(f => f.RecordId == recordId, cancellationToken) >= OutsideRecord.MostFiles)
                {
                    throw new DomainRuleException($"A record can have at most {OutsideRecord.MostFiles} files.");
                }

                record.FilesChanged();
                file = OutsideFile.Create(recordId, fileName, kind, content.Length, SHA256.HashData(content), actor.UserId, clock.GetUtcNow());
                database.OutsideFiles.Add(file);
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

        var scan = await ScanFileAsync(actor, recordId, file!.Id, cancellationToken) ?? ScanStatus.Waiting;
        return new OutsideFileView(file.Id, file.FileName, file.Size, scan, scan is not ScanStatus.Clean);
    }

    public async Task<ScanStatus?> ScanFileAsync(Actor actor, Guid recordId, Guid fileId, CancellationToken cancellationToken)
    {
        var waiting = await RunAsync(actor, (database, _) => database.OutsideFiles.AsNoTracking()
            .SingleOrDefaultAsync(f => f.Id == fileId && f.RecordId == recordId, cancellationToken), cancellationToken);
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

        var saved = await RunAsync(actor, async (database, clinic) =>
        {
            var file = await database.OutsideFiles.SingleOrDefaultAsync(f => f.Id == fileId, cancellationToken);
            if (file is null || file.Scan is not ScanStatus.Waiting)
            {
                return file?.Scan;
            }

            file.Record(result, clock.GetUtcNow());
            audit.Add(result is ScanStatus.Clean ? "document.clean" : "document.infected", actor.UserId, clinic, fileId, result is ScanStatus.Clean);
            await database.SaveChangesAsync(cancellationToken);
            return file.Scan;
        }, cancellationToken);
        if (saved is ScanStatus.Infected)
        {
            files.Delete(fileId);
        }

        return saved;
    }

    public async Task<bool> RemoveFileAsync(Actor actor, Guid recordId, Guid fileId, CancellationToken cancellationToken)
    {
        var removed = false;
        await ChangeAsync(actor, recordId, null, "document.removed", async (database, record) =>
        {
            if (await database.OutsideFiles.SingleOrDefaultAsync(f => f.Id == fileId && f.RecordId == recordId, cancellationToken) is { } file)
            {
                if (file.Scan is ScanStatus.Clean)
                {
                    throw new DomainRuleException("Proof cannot be taken away. If the record is wrong, end it and write it down again.");
                }

                record.FilesChanged();
                database.OutsideFiles.Remove(file);
                removed = true;
            }
        }, cancellationToken, () => removed);
        if (removed)
        {
            files.Delete(fileId);
        }

        return removed;
    }

    public async Task<DocumentContent?> OpenFileAsync(Actor actor, Guid recordId, Guid fileId, CancellationToken cancellationToken)
    {
        var file = await RunAsync(actor, async (database, clinic) =>
        {
            var found = await database.OutsideFiles.AsNoTracking()
                .SingleOrDefaultAsync(f => f.Id == fileId && f.RecordId == recordId && f.Scan == ScanStatus.Clean, cancellationToken);
            if (found is not null)
            {
                audit.Add("document.opened", actor.UserId, clinic, fileId);
                await database.SaveChangesAsync(cancellationToken);
            }

            return found;
        }, cancellationToken);
        return file is not null && await files.OpenAsync(fileId, file.Sha256, cancellationToken) is { } content
            ? new DocumentContent(file.FileName, file.ContentType, content)
            : null;
    }

    // ---------------------------------------------------------------- shared

    private OutsideSummary Summarize(OutsideRecord r, string insurer, IReadOnlyList<OutsideFile> proofs, Guid me) => new(r.Id, insurer, r.PatientNumber, r.Initials, r.ServiceDate,
        r.Answer, r.Way, r.Amount, r.ValidUntil, r.State, r.CheckedHow, r.ValidUntil < BusinessCalendar.Today(clock.GetUtcNow()), proofs.Any(f => f.Scan is ScanStatus.Clean),
        r.CanTakeFiles && r.RecordedBy != me && proofs.All(f => f.UploadedBy != me), r.RecordedAt);

    private static OutsideFileView View(OutsideFile f, OutsideRecord record) => new(f.Id, f.FileName, f.Size, f.Scan, record.CanTakeFiles && f.Scan is not ScanStatus.Clean);

    private Task<bool> ChangeAsync(Actor actor, Guid recordId, int? version, string action, Func<ZubeClaimDbContext, OutsideRecord, Task> work,
        CancellationToken cancellationToken, Func<bool>? happened = null) =>
        RunAsync(actor, async (database, clinic) =>
        {
            if (await database.OutsideRecords.FromSql($"SELECT * FROM app.outside_records WHERE id = {recordId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken) is not { } record)
            {
                return false;
            }

            if (version is { } seen)
            {
                record.RequireVersion(seen);
            }

            await work(database, record);
            if (happened?.Invoke() ?? true)
            {
                audit.Add(action, actor.UserId, clinic, recordId);
                await database.SaveChangesAsync(cancellationToken);
            }

            return true;
        }, cancellationToken);

    /// <summary>Otherwise a clinic could write down its own "yes" beside the real answer of that insurer.</summary>
    private static async Task RequireNotOnZubeClaimAsync(ZubeClaimDbContext database, string name, CancellationToken cancellationToken)
    {
        if (await database.Database.SqlQuery<bool>($"SELECT app.is_contracted_name({name}) AS \"Value\"").SingleAsync(cancellationToken))
        {
            throw new DomainRuleException("This insurer uses ZubeClaim, and you have a contract with it. Ask it here, so that the answer is its own.");
        }
    }

    private static void RequireAdministrator(Actor actor)
    {
        if (actor.Organization?.Role is not StaffRole.ProviderAdmin)
        {
            throw new DomainRuleException("Only the clinic's administrator can change this list.");
        }
    }

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Guid, Task<T>> work, CancellationToken cancellationToken) =>
        actor is { Organization: { Role: StaffRole.ProviderAdmin or StaffRole.ProviderClerk } clinic, MustSetUpTwoSteps: false }
            ? transactions.RunAsync(actor.UserId, clinic.Id, database => work(database, clinic.Id), cancellationToken)
            : throw new DomainRuleException("This is for clinic staff.");
}
