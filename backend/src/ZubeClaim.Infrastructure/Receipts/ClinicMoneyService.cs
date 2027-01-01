using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Receipts;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Receipts;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Receipts;

/// <summary>
/// Compares what insurers agreed to with what the clinic noted as arrived (ADR-043). Billing may not read decisions themselves,
/// so the database works out the amounts and hides a decision that waits for its second reviewer.
/// </summary>
public sealed class ClinicMoneyService(ActorTransaction transactions, AuditTrail audit, TimeProvider clock) : IClinicMoneyService
{
    private const int MostNotes = 200;

    private sealed record Row(Guid ClaimId, Guid InsurerId, string Insurer, string MemberNumber, DateOnly ServiceDate, string State, string? Part, DateOnly SentOn,
        decimal Billed, decimal Agreed, decimal Open, DateOnly? PaidOn, decimal Arrived, DateOnly? LastArrivedOn);
    private sealed record RefusalRow(string Insurer, string Reason, int Claims, decimal NotPaid);
    private sealed record TimeRow(string Insurer, int Answers, double? Median, double? Longest, int Waiting);
    private sealed record NoteRow(Guid Id, string Insurer, decimal Amount, DateOnly ArrivedOn, string Way, string? Reference, string NotedBy, DateTimeOffset NotedAt,
        string? TakenBackBy, DateTimeOffset? TakenBackAt, string? TakenBackReason);
    private sealed record PartRow(Guid PaymentId, Guid ClaimId, string MemberNumber, decimal Amount);

    public Task<MoneyOverview> OverviewAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, _) =>
        {
            var claims = await ReadAsync(database, cancellationToken);
            var refusals = await database.Database.SqlQuery<RefusalRow>($"""
                SELECT insurer AS "Insurer", reason AS "Reason", claims AS "Claims", not_paid AS "NotPaid" FROM app.refusal_reasons()
                """).ToListAsync(cancellationToken);
            var times = await database.Database.SqlQuery<TimeRow>($"""
                SELECT insurer AS "Insurer", answers AS "Answers", median_hours AS "Median", longest_hours AS "Longest", waiting AS "Waiting" FROM app.insurer_answer_times()
                """).ToListAsync(cancellationToken);
            return new MoneyOverview(
                [.. Enum.GetValues<MoneyPart>().Select(part =>
                {
                    var group = claims.Where(c => c.Part == part).ToList();
                    return new MoneyPartView(part, group.Count, group.Sum(c => c.Open),
                        [.. Enum.GetValues<MoneyAge>().Select(age => new MoneyAgeView(age, group.Count(c => c.Age == age), group.Where(c => c.Age == age).Sum(c => c.Open)))]);
                })],
                [.. claims.Where(c => c.Difference is not null).GroupBy(c => c.Difference!.Kind).OrderBy(g => g.Key).Select(g => new MoneyDifferenceSum(g.Key, g.Count(), g.Sum(c => c.Difference!.Amount)))],
                [.. refusals.Select(r => new RefusalView(r.Insurer, Enum.Parse<DecisionReason>(r.Reason), r.Claims, r.NotPaid))],
                [.. times.Select(t => new AnswerTimeView(t.Insurer, t.Answers, t.Median, t.Longest, t.Waiting))]);
        }, cancellationToken);

    public Task<IReadOnlyList<MoneyClaimView>> ClaimsAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<MoneyClaimView>>(actor, async (database, _) => [.. (await ReadAsync(database, cancellationToken)).Take(IClinicMoneyService.MostShown)], cancellationToken);

    public Task<IReadOnlyList<ReceivedView>> ReceivedAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<ReceivedView>>(actor, async (database, _) =>
        {
            var notes = await database.Database.SqlQuery<NoteRow>($"""
                SELECT id AS "Id", insurer AS "Insurer", amount AS "Amount", arrived_on AS "ArrivedOn", way AS "Way", reference AS "Reference", noted_by AS "NotedBy", noted_at AS "NotedAt",
                  taken_back_by AS "TakenBackBy", taken_back_at AS "TakenBackAt", taken_back_reason AS "TakenBackReason" FROM app.received_notes({MostNotes})
                """).ToListAsync(cancellationToken);
            var ids = notes.Select(n => n.Id).ToArray();
            var parts = (await database.Database.SqlQuery<PartRow>($"""
                SELECT p.payment_id AS "PaymentId", p.claim_id AS "ClaimId", l.member_number AS "MemberNumber", p.amount AS "Amount"
                FROM app.received_parts p JOIN app.claim_labels() l ON l.claim_id = p.claim_id WHERE p.payment_id = ANY ({ids}) ORDER BY p.id
                """).ToListAsync(cancellationToken)).ToLookup(p => p.PaymentId);
            return [.. notes.Select(n => new ReceivedView(n.Id, n.Insurer, n.Amount, n.ArrivedOn, Enum.Parse<ReceivedWay>(n.Way), n.Reference, n.NotedBy, n.NotedAt, n.Amount - parts[n.Id].Sum(p => p.Amount),
                n.TakenBackAt is { } at ? new TakenBackView(n.TakenBackBy!, at, n.TakenBackReason!) : null, [.. parts[n.Id].Select(p => new ReceivedPartView(p.ClaimId, p.MemberNumber, p.Amount))]))];
        }, cancellationToken);

    public Task<Guid> NoteAsync(Actor actor, Guid insurerId, Guid creationKey, ReceivedFacts facts, IReadOnlyList<(Guid ClaimId, decimal Amount)> parts, bool isAnother,
        CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, clinic) =>
        {
            if (creationKey == Guid.Empty)
            {
                throw new DomainRuleException("The request has no key. Reload the page and try again.");
            }

            // One note at a time for each clinic and insurer, so that two people cannot write down the same money at the same moment.
            await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({clinic.ToString() + insurerId}, 11))", cancellationToken);
            if (await database.ReceivedPayments.AsNoTracking().SingleOrDefaultAsync(p => p.CreationKey == creationKey, cancellationToken) is { } same)
            {
                return same.Id;
            }

            var (payment, shares) = ReceivedPayment.Note(clinic, insurerId, creationKey, facts, parts, actor.UserId, clock.GetUtcNow());
            var earlier = await database.ReceivedPayments.AsNoTracking().Where(p => p.InsurerId == insurerId && p.Amount == facts.Amount && p.TakenBackAt == null).ToListAsync(cancellationToken);
            if (!isAnother && earlier.Any(p => p.LooksLike(payment)))
            {
                throw new ClaimConflictException("This looks like money that is already noted: the same insurer, amount, and reference or day. If it is another payment, say so and send it again.");
            }

            database.ReceivedPayments.Add(payment);
            audit.Add("money.received_noted", actor.UserId, clinic, payment.Id);
            await database.SaveChangesAsync(cancellationToken);
            database.ReceivedParts.AddRange(shares);
            await database.SaveChangesAsync(cancellationToken);
            return payment.Id;
        }, cancellationToken);

    public Task<bool> TakeBackAsync(Actor actor, Guid paymentId, string reason, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, clinic) =>
        {
            if (await database.ReceivedPayments.FromSql($"SELECT * FROM app.received_payments WHERE id = {paymentId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken) is not { } payment)
            {
                return false;
            }

            payment.TakeBack(reason, actor.UserId, clock.GetUtcNow());
            audit.Add("money.received_taken_back", actor.UserId, clinic, paymentId);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    private async Task<List<MoneyClaimView>> ReadAsync(ZubeClaimDbContext database, CancellationToken cancellationToken)
    {
        var today = BusinessCalendar.Today(clock.GetUtcNow());
        var rows = await database.Database.SqlQuery<Row>($"""
            SELECT claim_id AS "ClaimId", insurer_id AS "InsurerId", insurer AS "Insurer", member_number AS "MemberNumber", service_date AS "ServiceDate", state AS "State", part AS "Part", sent_on AS "SentOn",
              billed AS "Billed", agreed AS "Agreed", open AS "Open", paid_on AS "PaidOn", arrived AS "Arrived", last_arrived_on AS "LastArrivedOn" FROM app.clinic_money() ORDER BY sent_on, claim_id
            """).ToListAsync(cancellationToken);
        return [.. rows.Select(r => new MoneyClaimView(r.ClaimId, r.InsurerId, r.Insurer, r.MemberNumber, r.ServiceDate, Enum.Parse<ClaimState>(r.State), r.Part is null ? null : Enum.Parse<MoneyPart>(r.Part),
            UnpaidClaims.Age(r.SentOn, today), r.SentOn, r.Billed, r.Agreed, r.Arrived, r.Open, UnpaidClaims.Compare(r.Agreed, r.Arrived, r.PaidOn, r.LastArrivedOn)))
            .Where(c => c.Part is not null || c.Difference is not null)];
    }

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Guid, Task<T>> work, CancellationToken cancellationToken)
    {
        var clinic = actor.RequireDuty(ClinicDuties.Billing);
        return actor.UsedTwoSteps ? transactions.RunAsync(actor.UserId, clinic.Id, database => work(database, clinic.Id), cancellationToken) : throw new DomainRuleException("First set up two-step sign-in.");
    }
}
