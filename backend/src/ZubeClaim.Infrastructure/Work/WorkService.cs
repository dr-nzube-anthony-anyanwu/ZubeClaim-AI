using Microsoft.EntityFrameworkCore;
using Npgsql;
using ZubeClaim.Application.Security;
using ZubeClaim.Application.Work;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Visits;
using ZubeClaim.Domain.Work;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Work;

/// <summary>Reads app.work_list, which decides by duty what a person learns. The database also guards who may take or pass a task.</summary>
public sealed class WorkService(ActorTransaction transactions, AuditTrail audit, TimeProvider clock) : IWorkService
{
    private sealed record Row(string Kind, Guid Id, string Person, string Partner, DateOnly CareOn, string State, bool IsUsed, bool IsAccepted, DateOnly? Until, bool IsMineToCheck,
        bool IsOver, bool IsTreated, Guid? TakenBy, string? TakenByName, DateTimeOffset At);

    public Task<IReadOnlyList<WorkItem>> ListAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<WorkItem>>(actor, async (database, clinic) =>
        {
            var today = BusinessCalendar.Today(clock.GetUtcNow());
            var rows = await database.Database.SqlQuery<Row>($"""
                SELECT kind AS "Kind", id AS "Id", person AS "Person", partner AS "Partner", care_on AS "CareOn", state AS "State", is_used AS "IsUsed", is_accepted AS "IsAccepted", until AS "Until",
                  is_mine_to_check AS "IsMineToCheck", is_over AS "IsOver", is_treated AS "IsTreated", taken_by AS "TakenBy", taken_by_name AS "TakenByName", at AS "At" FROM app.work_list()
                """).ToListAsync(cancellationToken);
            return [.. rows.Select(r => Describe(r, clinic.Duties, actor.UserId, today)).OrderBy(w => w.Next).ThenByDescending(w => w.At)];
        }, cancellationToken);

    public Task<IReadOnlyList<ColleagueView>> ListColleaguesAsync(Actor actor, WorkKind kind, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<ColleagueView>>(actor, async (database, _) => await database.Database
            .SqlQuery<ColleagueView>($"SELECT id AS \"Id\", name AS \"Name\" FROM app.work_colleagues({kind.ToString()}) ORDER BY name").ToListAsync(cancellationToken), cancellationToken);

    public async Task<bool> TakeAsync(Actor actor, WorkKind kind, Guid subjectId, CancellationToken cancellationToken)
    {
        try
        {
            return await RunAsync(actor, async (database, clinic) =>
            {
                if (!clinic.Duties.HasAny(WorkTask.DutiesFor(kind)) || !await ExistsAsync(database, kind, subjectId, cancellationToken))
                {
                    return false;
                }

                if (await FindAsync(database, kind, subjectId, cancellationToken) is { } taken)
                {
                    return taken.TakenBy == actor.UserId ? true : throw new ClaimConflictException("A colleague already has this. You can still help, or ask for it.");
                }

                database.WorkTasks.Add(WorkTask.Take(clinic.Id, kind, subjectId, actor.UserId, clock.GetUtcNow()));
                audit.Add("work.taken", actor.UserId, clinic.Id, subjectId);
                await database.SaveChangesAsync(cancellationToken);
                return true;
            }, cancellationToken);
        }
        catch (DbUpdateException problem) when (problem.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ClaimConflictException("A colleague was faster and has this now.");
        }
    }

    public Task<bool> GiveBackAsync(Actor actor, WorkKind kind, Guid subjectId, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, clinic) =>
        {
            if (await FindAsync(database, kind, subjectId, cancellationToken) is not { } task)
            {
                return false;
            }

            RequireHolder(actor, task);
            database.WorkTasks.Remove(task);
            audit.Add("work.given_back", actor.UserId, clinic.Id, subjectId);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    public Task<bool> PassAsync(Actor actor, WorkKind kind, Guid subjectId, Guid colleagueId, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, clinic) =>
        {
            if (await FindAsync(database, kind, subjectId, cancellationToken) is not { } task)
            {
                return false;
            }

            RequireHolder(actor, task);
            if (!await database.Database.SqlQuery<bool>($"SELECT EXISTS (SELECT FROM app.work_colleagues({kind.ToString()}) k WHERE k.id = {colleagueId}) AS \"Value\"").SingleAsync(cancellationToken))
            {
                throw new DomainRuleException("Choose a colleague with the right duty.");
            }

            task.PassTo(colleagueId, clock.GetUtcNow());
            audit.Add("work.passed", actor.UserId, clinic.Id, subjectId);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    private static WorkItem Describe(Row r, ClinicDuties mine, Guid me, DateOnly today)
    {
        var kind = Enum.Parse<WorkKind>(r.Kind);
        var next = Next(kind, r, today);
        var isMine = r.TakenBy == me;
        return new WorkItem(kind, r.Id, r.Person, r.Partner, r.CareOn, r.State, next, mine.HasAny(WorkTask.DutiesFor(kind, next)) && (r.TakenBy is null || isMine),
            mine.HasAny(WorkTask.DutiesFor(kind)), next is not WorkNext.Nothing && r.TakenBy is null && mine.HasAny(WorkTask.DutiesFor(kind)), r.TakenByName, isMine, r.At);
    }

    private static WorkNext Next(WorkKind kind, Row r, DateOnly today) => (kind, r.State) switch
    {
        (WorkKind.Visit, _) => today > r.CareOn.AddDays(Visit.DaysAfterCare) ? WorkNext.CloseVisit : WorkNext.ContinueVisit,
        (WorkKind.Outside, "Recorded" or "Doubted") => r.IsMineToCheck ? WorkNext.CheckOutside : WorkNext.Nothing,
        (WorkKind.Outside, _) => WorkNext.Nothing,
        (_, "NeedsInformation") => WorkNext.AnswerInsurer,
        (WorkKind.Authorization, "Approved" or "PartiallyApproved") => r.IsUsed || r.Until < today ? WorkNext.Nothing
            : r.Until <= today.AddDays(WorkTask.SoonDays) ? WorkNext.UseApprovalSoon : WorkNext.UseApproval,
        (WorkKind.Authorization, "Requested" or "UnderReview") => r.IsOver && !r.IsTreated ? WorkNext.NoAnswerInTime : WorkNext.WaitForInsurer,
        (WorkKind.Authorization, "Withdrawn") => r.CareOn >= today ? WorkNext.ReadWithdrawal : WorkNext.Nothing,
        (WorkKind.Claim, "Draft") => WorkNext.SendClaim,
        (WorkKind.Claim, "PartiallyApproved") => r.IsAccepted ? WorkNext.WaitForPayment : WorkNext.AcceptOrAppeal,
        (WorkKind.Claim, "Denied") => WorkNext.ReadRefusal,
        (WorkKind.Claim, "Submitted" or "UnderReview" or "Resubmitted" or "AppealPending") => WorkNext.WaitForInsurer,
        (WorkKind.Claim, "Approved" or "SettlementPending" or "SettlementFailed") => WorkNext.WaitForPayment,
        _ => WorkNext.Nothing,
    };

    private static void RequireHolder(Actor actor, WorkTask task)
    {
        if (task.TakenBy != actor.UserId && actor.Organization!.Role is not StaffRole.ProviderAdmin)
        {
            throw new DomainRuleException("Only the colleague who has this, or the administrator, can hand it over.");
        }
    }

    private static Task<bool> ExistsAsync(ZubeClaimDbContext database, WorkKind kind, Guid id, CancellationToken cancellationToken) =>
        database.Database.SqlQuery<bool>($"SELECT app.is_our_work({kind.ToString()}, {id}) AS \"Value\"").SingleAsync(cancellationToken);

    private static Task<WorkTask?> FindAsync(ZubeClaimDbContext database, WorkKind kind, Guid id, CancellationToken cancellationToken) =>
        database.WorkTasks.SingleOrDefaultAsync(t => t.Kind == kind && t.SubjectId == id, cancellationToken);

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, ActiveOrganization, Task<T>> work, CancellationToken cancellationToken) =>
        transactions.RunAsync(actor.UserId, actor.RequireDuty(ClinicDuties.All).Id, database => work(database, actor.Organization!), cancellationToken);
}
