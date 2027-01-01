using Microsoft.EntityFrameworkCore;
using ZubeClaim.Application.Receipts;
using ZubeClaim.Application.Security;
using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Domain.Outside;
using ZubeClaim.Domain.Receipts;
using ZubeClaim.Infrastructure.Persistence;

namespace ZubeClaim.Infrastructure.Receipts;

/// <summary>
/// Compares bills to insurers outside ZubeClaim with what the clinic noted as arrived (ADR-043). Billing may not read the outside
/// records themselves, so the database gives out only the file number, the day and the amounts.
/// </summary>
public sealed class OutsideMoneyService(ActorTransaction transactions, AuditTrail audit, TimeProvider clock) : IOutsideMoneyService
{
    private const int MostNotes = 200;

    private sealed record Row(Guid RecordId, Guid InsurerId, string Insurer, string PatientNumber, DateOnly ServiceDate, string State, decimal Named,
        Guid? BillId, decimal? Billed, DateOnly? SentOn, decimal Arrived, DateOnly? LastArrivedOn);
    private sealed record RefusalRow(string Insurer, string? Reason, int Answers);
    private sealed record TimeRow(string Insurer, int Answers, double? Median, double? Longest, int WithoutDay);
    private sealed record BillRow(Guid Id, string Insurer, string PatientNumber, decimal Amount, DateOnly SentOn, string NotedBy, DateTimeOffset NotedAt,
        string? TakenBackBy, DateTimeOffset? TakenBackAt, string? TakenBackReason);
    private sealed record PaymentRow(Guid Id, string Insurer, decimal Amount, DateOnly ArrivedOn, string Way, string? Reference, string NotedBy, DateTimeOffset NotedAt,
        string? TakenBackBy, DateTimeOffset? TakenBackAt, string? TakenBackReason);
    private sealed record PartRow(Guid PaymentId, Guid BillId, string PatientNumber, decimal Amount);

    public Task<OutsideMoneyOverview> OverviewAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, _) =>
        {
            var found = await ReadAsync(database, cancellationToken);
            var bills = found.Where(r => r.Bill is not null).Select(r => r.Bill!).ToList();
            var open = bills.Where(b => b.Open > 0).ToList();
            var refusals = await database.Database.SqlQuery<RefusalRow>($"""
                SELECT insurer AS "Insurer", reason AS "Reason", answers AS "Answers" FROM app.outside_refusals()
                """).ToListAsync(cancellationToken);
            var times = await database.Database.SqlQuery<TimeRow>($"""
                SELECT insurer AS "Insurer", answers AS "Answers", median_hours AS "Median", longest_hours AS "Longest", without_day AS "WithoutDay" FROM app.outside_answer_times()
                """).ToListAsync(cancellationToken);
            return new OutsideMoneyOverview(open.Count, open.Sum(b => b.Open),
                [.. Enum.GetValues<MoneyAge>().Select(age => new OutsideAgeView(age, open.Count(b => b.Age == age), open.Where(b => b.Age == age).Sum(b => b.Open)))],
                found.Count(r => r.Bill is null),
                [.. bills.Where(b => b.Difference is not null).GroupBy(b => b.Difference!.Kind).OrderBy(g => g.Key).Select(g => new OutsideDifferenceSum(g.Key, g.Count(), g.Sum(b => b.Difference!.Amount)))],
                [.. refusals.Select(r => new OutsideRefusalView(r.Insurer, r.Reason is null ? null : Enum.Parse<OutsideRefusal>(r.Reason), r.Answers))],
                [.. times.Select(t => new OutsideTimeView(t.Insurer, t.Answers, t.Median, t.Longest, t.WithoutDay))]);
        }, cancellationToken);

    public Task<IReadOnlyList<OutsideMoneyView>> ListAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<OutsideMoneyView>>(actor, async (database, _) =>
            [.. (await ReadAsync(database, cancellationToken)).Where(r => r.Bill is null || r.Bill.Open > 0 || r.Bill.Difference is not null).Take(IOutsideMoneyService.MostShown)], cancellationToken);

    // ---------------------------------------------------------------- bills

    public Task<IReadOnlyList<OutsideBillView>> BillsAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<OutsideBillView>>(actor, async (database, _) => [.. (await database.Database.SqlQuery<BillRow>($"""
            SELECT id AS "Id", insurer AS "Insurer", patient_number AS "PatientNumber", amount AS "Amount", sent_on AS "SentOn", noted_by AS "NotedBy", noted_at AS "NotedAt",
              taken_back_by AS "TakenBackBy", taken_back_at AS "TakenBackAt", taken_back_reason AS "TakenBackReason" FROM app.outside_bill_notes({MostNotes})
            """).ToListAsync(cancellationToken)).Select(b => new OutsideBillView(b.Id, b.Insurer, b.PatientNumber, b.Amount, b.SentOn, b.NotedBy, b.NotedAt,
                TakenBack(b.TakenBackBy, b.TakenBackAt, b.TakenBackReason)))], cancellationToken);

    public Task<Guid?> NoteBillAsync(Actor actor, Guid recordId, Guid creationKey, decimal amount, DateOnly sentOn, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, clinic) =>
        {
            RequireKey(creationKey);
            // One at a time for each record, so that two people cannot note its bill twice.
            await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({clinic.ToString() + recordId}, 12))", cancellationToken);
            if (await database.OutsideBills.AsNoTracking().SingleOrDefaultAsync(b => b.CreationKey == creationKey, cancellationToken) is { } same)
            {
                return same.Id;
            }

            if ((await ReadAsync(database, cancellationToken)).SingleOrDefault(r => r.RecordId == recordId) is not { } record)
            {
                return (Guid?)null;
            }

            if (record.Bill is not null)
            {
                throw new ClaimConflictException("A bill is already noted for this record. If it is wrong, take it back first.");
            }

            var bill = OutsideBill.Note(clinic, recordId, record.ServiceDate, creationKey, amount, sentOn, actor.UserId, clock.GetUtcNow());
            database.OutsideBills.Add(bill);
            audit.Add("outside.bill_noted", actor.UserId, clinic, bill.Id);
            await database.SaveChangesAsync(cancellationToken);
            return bill.Id;
        }, cancellationToken);

    public Task<bool> TakeBillBackAsync(Actor actor, Guid billId, string reason, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, clinic) =>
        {
            if (await database.OutsideBills.FromSql($"SELECT * FROM app.outside_bills WHERE id = {billId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken) is not { } bill)
            {
                return false;
            }

            var hasMoney = await database.OutsidePaymentParts.AnyAsync(p => p.BillId == billId && database.OutsidePayments.Any(n => n.Id == p.PaymentId && n.TakenBackAt == null), cancellationToken);
            bill.TakeBack(reason, hasMoney, actor.UserId, clock.GetUtcNow());
            audit.Add("outside.bill_taken_back", actor.UserId, clinic, billId);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    // ---------------------------------------------------------------- money that arrived

    public Task<IReadOnlyList<OutsidePaymentView>> PaymentsAsync(Actor actor, CancellationToken cancellationToken) =>
        RunAsync<IReadOnlyList<OutsidePaymentView>>(actor, async (database, _) =>
        {
            var notes = await database.Database.SqlQuery<PaymentRow>($"""
                SELECT id AS "Id", insurer AS "Insurer", amount AS "Amount", arrived_on AS "ArrivedOn", way AS "Way", reference AS "Reference", noted_by AS "NotedBy", noted_at AS "NotedAt",
                  taken_back_by AS "TakenBackBy", taken_back_at AS "TakenBackAt", taken_back_reason AS "TakenBackReason" FROM app.outside_payment_notes({MostNotes})
                """).ToListAsync(cancellationToken);
            var ids = notes.Select(n => n.Id).ToArray();
            var parts = (await database.Database.SqlQuery<PartRow>($"""
                SELECT payment_id AS "PaymentId", bill_id AS "BillId", patient_number AS "PatientNumber", amount AS "Amount" FROM app.outside_payment_lines({ids})
                """).ToListAsync(cancellationToken)).ToLookup(p => p.PaymentId);
            return [.. notes.Select(n => new OutsidePaymentView(n.Id, n.Insurer, n.Amount, n.ArrivedOn, Enum.Parse<ReceivedWay>(n.Way), n.Reference, n.NotedBy, n.NotedAt, n.Amount - parts[n.Id].Sum(p => p.Amount),
                TakenBack(n.TakenBackBy, n.TakenBackAt, n.TakenBackReason), [.. parts[n.Id].Select(p => new OutsidePartView(p.BillId, p.PatientNumber, p.Amount))]))];
        }, cancellationToken);

    public Task<Guid?> NotePaymentAsync(Actor actor, Guid insurerId, Guid creationKey, ReceivedFacts facts, IReadOnlyList<(Guid BillId, decimal Amount)> parts, bool isAnother,
        CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, clinic) =>
        {
            RequireKey(creationKey);
            // One note at a time for each clinic and insurer, so that two people cannot write down the same money at the same moment.
            await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({clinic.ToString() + insurerId}, 13))", cancellationToken);
            if (await database.OutsidePayments.AsNoTracking().SingleOrDefaultAsync(p => p.CreationKey == creationKey, cancellationToken) is { } same)
            {
                return same.Id;
            }

            if ((await ReadAsync(database, cancellationToken)).All(r => r.InsurerId != insurerId || r.Bill is null))
            {
                return (Guid?)null; // not an insurer to which this clinic sent a bill
            }

            var (payment, shares) = OutsidePayment.Note(clinic, insurerId, creationKey, facts, parts, actor.UserId, clock.GetUtcNow());
            var earlier = await database.OutsidePayments.AsNoTracking().Where(p => p.InsurerId == insurerId && p.Amount == facts.Amount && p.TakenBackAt == null).ToListAsync(cancellationToken);
            if (!isAnother && earlier.Any(p => p.LooksLike(payment)))
            {
                throw new ClaimConflictException("This looks like money that is already noted: the same insurer, amount, and reference or day. If it is another payment, say so and send it again.");
            }

            database.OutsidePayments.Add(payment);
            audit.Add("outside.money_noted", actor.UserId, clinic, payment.Id);
            await database.SaveChangesAsync(cancellationToken);
            database.OutsidePaymentParts.AddRange(shares);
            await database.SaveChangesAsync(cancellationToken);
            return payment.Id;
        }, cancellationToken);

    public Task<bool> TakePaymentBackAsync(Actor actor, Guid paymentId, string reason, CancellationToken cancellationToken) =>
        RunAsync(actor, async (database, clinic) =>
        {
            if (await database.OutsidePayments.FromSql($"SELECT * FROM app.outside_payments WHERE id = {paymentId} FOR UPDATE").SingleOrDefaultAsync(cancellationToken) is not { } payment)
            {
                return false;
            }

            payment.TakeBack(reason, actor.UserId, clock.GetUtcNow());
            audit.Add("outside.money_taken_back", actor.UserId, clinic, paymentId);
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }, cancellationToken);

    // ---------------------------------------------------------------- shared

    private async Task<List<OutsideMoneyView>> ReadAsync(ZubeClaimDbContext database, CancellationToken cancellationToken)
    {
        var today = BusinessCalendar.Today(clock.GetUtcNow());
        var rows = await database.Database.SqlQuery<Row>($"""
            SELECT record_id AS "RecordId", insurer_id AS "InsurerId", insurer AS "Insurer", patient_number AS "PatientNumber", service_date AS "ServiceDate", state AS "State", named AS "Named",
              bill_id AS "BillId", billed AS "Billed", sent_on AS "SentOn", arrived AS "Arrived", last_arrived_on AS "LastArrivedOn" FROM app.outside_money() ORDER BY COALESCE(sent_on, service_date), record_id
            """).ToListAsync(cancellationToken);
        return [.. rows.Select(r => new OutsideMoneyView(r.RecordId, r.InsurerId, r.Insurer, r.PatientNumber, r.ServiceDate, Enum.Parse<OutsideState>(r.State), r.Named, Billed(r, today)))];
    }

    private static OutsideBilled? Billed(Row r, DateOnly today)
    {
        if (r is not { BillId: { } id, Billed: { } billed, SentOn: { } sentOn })
        {
            return null;
        }

        var expected = OutsideBill.Expected(billed, r.Named);
        // An outside insurer never tells us that it paid, so "nothing arrived" is an unpaid bill and not a difference.
        return new OutsideBilled(id, billed, sentOn, UnpaidClaims.Age(sentOn, today), expected, r.Arrived, Math.Max(expected - r.Arrived, 0), UnpaidClaims.Compare(expected, r.Arrived, null, r.LastArrivedOn));
    }

    private static TakenBackView? TakenBack(string? by, DateTimeOffset? at, string? reason) => at is { } moment ? new TakenBackView(by!, moment, reason!) : null;

    private static void RequireKey(Guid key)
    {
        if (key == Guid.Empty)
        {
            throw new DomainRuleException("The request has no key. Reload the page and try again.");
        }
    }

    private Task<T> RunAsync<T>(Actor actor, Func<ZubeClaimDbContext, Guid, Task<T>> work, CancellationToken cancellationToken)
    {
        var clinic = actor.RequireDuty(ClinicDuties.Billing);
        return actor.UsedTwoSteps ? transactions.RunAsync(actor.UserId, clinic.Id, database => work(database, clinic.Id), cancellationToken) : throw new DomainRuleException("First set up two-step sign-in.");
    }
}
