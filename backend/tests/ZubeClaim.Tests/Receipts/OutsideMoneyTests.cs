using System.Globalization;
using System.Net;
using System.Text.Json;
using ZubeClaim.Domain.Organizations;
using ZubeClaim.Tests.Portals;
using ZubeClaim.Tests.Support;
using A = ZubeClaim.Tests.Support.AuthorizationDesk;
using D = ZubeClaim.Tests.Support.OutsideDesk;
using M = ZubeClaim.Tests.Support.OutsideMoneyDesk;

namespace ZubeClaim.Tests.Receipts;

/// <summary>Bills to insurers outside ZubeClaim, and what arrived for them (ADR-043, TR-120 to TR-123).</summary>
public sealed class OutsideMoneyTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
    private static DateOnly Ago(int days) => Insurer.Today.AddDays(-days);

    [Fact]
    public async Task Nothing_is_expected_without_a_bill_and_bills_by_age_add_up_to_the_kobo()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await D.OpenAsync(factory);
        var (clerk, me) = (desk.Clerk, await MemberPortalTests.UserIdAsync(desk.Clerk));
        var random = new Random(7);
        var expected = new Dictionary<string, decimal> { ["UpTo30"] = 0, ["UpTo60"] = 0, ["UpTo90"] = 0, ["Over90"] = 0 };
        var records = new List<(Guid Id, int Days, string Age, decimal Price)>();
        foreach (var (days, age) in new[] { (0, "UpTo30"), (30, "UpTo30"), (31, "UpTo60"), (60, "UpTo60"), (61, "UpTo90"), (90, "UpTo90"), (91, "Over90"), (200, "Over90") })
        {
            var price = random.Next(100, 2_000_000) / 100m;
            records.Add((await M.PastAsync(desk, me, days, price), days, age, price));
        }

        await desk.RecordedAsync(("answer", "No"), ("amount", null), ("validUntil", null)); // nobody bills a "no"
        await desk.RecordedAsync(("serviceDate", A.Day(Insurer.Today.AddDays(3)))); // not treated yet
        Assert.Equal((0, "0.00"), await M.OpenAsync(clerk));
        Assert.Equal(records.Count, (await clerk.JsonAsync(M.Root)).GetProperty("notBilled").GetInt32());

        foreach (var (id, days, age, price) in records)
        {
            // A bill above what the insurer named: it owes only what it named.
            await M.BilledAsync(clerk, id, (price + (days == 31 ? 500 : 0)).ToString("0.00", CultureInfo.InvariantCulture), Ago(days));
            expected[age] += price;
        }

        var overview = await clerk.JsonAsync(M.Root);
        Assert.Equal(expected.Select(e => (e.Key, e.Value.ToString("0.00", CultureInfo.InvariantCulture))),
            overview.GetProperty("ages").EnumerateArray().Select(a => (a.GetProperty("age").GetString()!, a.GetProperty("amount").GetString()!)));
        Assert.Equal((8, expected.Values.Sum().ToString("0.00", CultureInfo.InvariantCulture)), await M.OpenAsync(clerk));
        var list = (await clerk.JsonAsync($"{M.Root}/records")).EnumerateArray().ToList();
        Assert.Equal(expected.Values.Sum(), list.Sum(r => decimal.Parse(r.GetProperty("bill").GetProperty("open").GetString()!, CultureInfo.InvariantCulture)));

        // Insurers on ZubeClaim are counted on their own.
        var native = await clerk.JsonAsync(MoneyDesk.Root);
        Assert.All(native.GetProperty("parts").EnumerateArray(), p => Assert.Equal(0, p.GetProperty("claims").GetInt32()));
        Assert.Equal((0, 0), (native.GetProperty("refusals").GetArrayLength(), native.GetProperty("answerTimes").GetArrayLength()));
    }

    [Fact]
    public async Task Missing_money_of_an_outside_bill_is_shown_and_mistakes_are_taken_back_in_order()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await D.OpenAsync(factory);
        var clerk = desk.Clerk;
        var id = await desk.RecordedAsync(("serviceDate", A.Day(Ago(5))));
        var before = (await D.ReadAsync(clerk, id)).GetRawText();
        var bill = await M.BilledAsync(clerk, id, "40000.00", Ago(4));
        Assert.Null(await M.DifferenceAsync(clerk, id)); // unpaid, and nobody said that it was paid
        var note = await M.NotedAsync(clerk, desk.InsurerId, "39600.00", "CHQ 12", Ago(1), (bill, "39500.00"));
        Assert.Equal(("TooLittle", "500.00", A.Day(Ago(1))), await M.DifferenceAsync(clerk, id));
        Assert.Equal((1, "500.00"), await M.OpenAsync(clerk));
        var shown = (await clerk.JsonAsync($"{M.Root}/received")).EnumerateArray().Single();
        Assert.Equal(("100.00", "F-1024", "Fictional Person"), (shown.GetProperty("notMatched").GetString(), shown.GetProperty("bills")[0].GetProperty("patientNumber").GetString(), shown.GetProperty("notedBy").GetString()));
        await M.NotedAsync(clerk, desk.InsurerId, "520.00", "CHQ 13", null, (bill, "520.00"));
        Assert.Equal(("TooMuch", "20.00", A.Day(Insurer.Today)), await M.DifferenceAsync(clerk, id));
        Assert.Equal((0, "0.00"), await M.OpenAsync(clerk));

        // A bill with money cannot disappear. First the notes go, then the bill.
        var refused = await M.TakeBackAsync(clerk, "bills", bill);
        Assert.Equal(HttpStatusCode.Conflict, refused.Status);
        Assert.Contains("Money is noted for this bill", refused.Text, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await M.TakeBackAsync(clerk, "received", note, "no")).Status);
        foreach (var payment in (await clerk.JsonAsync($"{M.Root}/received")).EnumerateArray().Select(p => p.GetProperty("id").GetGuid()).ToList())
        {
            Assert.Equal(HttpStatusCode.NoContent, (await M.TakeBackAsync(clerk, "received", payment)).Status);
            Assert.Equal(HttpStatusCode.Conflict, (await M.TakeBackAsync(clerk, "received", payment)).Status);
        }

        Assert.Equal((1, "40000.00"), await M.OpenAsync(clerk));
        Assert.Equal(HttpStatusCode.NoContent, (await M.TakeBackAsync(clerk, "bills", bill, "Wrong amount.")).Status);
        Assert.Equal((0, "0.00"), await M.OpenAsync(clerk));
        var old = (await clerk.JsonAsync($"{M.Root}/bills")).EnumerateArray().Single().GetProperty("takenBack");
        Assert.Equal(("Wrong amount.", "Fictional Person"), (old.GetProperty("reason").GetString(), old.GetProperty("by").GetString()));
        Assert.Equal(before, (await D.ReadAsync(clerk, id)).GetRawText()); // the answer itself never changed

        // A new bill, and the record ends: the money is still open.
        await M.BilledAsync(clerk, id, "35000.00", Ago(3));
        Assert.Equal(HttpStatusCode.NoContent, await D.SayAsync(clerk, id, "end", "No longer valid."));
        Assert.Equal((1, "35000.00"), await M.OpenAsync(clerk));
    }

    [Fact]
    public async Task A_bill_and_its_money_are_noted_once_also_by_five_people_at_the_same_moment()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await D.OpenAsync(factory);
        var clerk = desk.Clerk;
        var (id, second) = (await desk.RecordedAsync(), await desk.RecordedAsync());
        var billed = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            using var response = await M.BillAsync(clerk, id, "100.00");
            return response.StatusCode;
        }));
        Assert.Equal((1, 4), (billed.Count(s => s is HttpStatusCode.Created), billed.Count(s => s is HttpStatusCode.Conflict)));
        var bill = (await clerk.JsonAsync($"{M.Root}/bills"))[0].GetProperty("id").GetGuid();
        var key = Guid.NewGuid();
        using var first = await M.BillAsync(clerk, second, "50.00", key: key);
        using var again = await M.BillAsync(clerk, second, "50.00", key: key);
        Assert.Equal((HttpStatusCode.Created, await first.Content.ReadAsStringAsync(Cancel)), (again.StatusCode, await again.Content.ReadAsStringAsync(Cancel))); // a double click

        var noted = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            using var response = await M.NoteAsync(clerk, desk.InsurerId, "100.00", "TRF 1", bills: (bill, "100.00"));
            return response.StatusCode;
        }));
        Assert.Equal((1, 4), (noted.Count(s => s is HttpStatusCode.Created), noted.Count(s => s is HttpStatusCode.Conflict)));
        using var another = await M.NoteAsync(clerk, desk.InsurerId, "100.00", "TRF 1", isAnother: true);
        Assert.Equal(HttpStatusCode.Created, another.StatusCode);

        // Impossible notes are refused for their own reason, and nothing of them stays.
        var refusedRecord = await desk.RecordedAsync(("answer", "No"), ("amount", null), ("validUntil", null));
        var open = await desk.RecordedAsync(("serviceDate", A.Day(Ago(2))));
        var other = (await desk.AddInsurerAsync("ZC-Fictional Second Paper Health")).Id;
        var theirs = await M.BilledAsync(clerk, await desk.RecordedAsync(("insurerId", other)), "10.00");
        foreach (var (record, amount, day, status, reason) in new[]
        {
            (open, "0.00", Ago(0), HttpStatusCode.UnprocessableEntity, "Enter the amount"), (open, "1.00", Ago(-1), HttpStatusCode.UnprocessableEntity, "between the day of care and today"),
            (open, "1.00", Ago(3), HttpStatusCode.UnprocessableEntity, "between the day of care and today"), (refusedRecord, "1.00", Ago(0), HttpStatusCode.NotFound, ""), (Guid.NewGuid(), "1.00", Ago(0), HttpStatusCode.NotFound, ""),
        })
        {
            using var refused = await M.BillAsync(clerk, record, amount, day);
            Assert.Equal((amount, day, status), (amount, day, refused.StatusCode));
            Assert.Contains(reason, await refused.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        }

        foreach (var (insurer, amount, reference, to, part, status, reason) in new[]
        {
            (desk.InsurerId, "10.00", "TRF 3", bill, "10.01", HttpStatusCode.UnprocessableEntity, "add up to more"), (desk.InsurerId, "10.00", "12345678901", bill, "1.00", HttpStatusCode.UnprocessableEntity, "11 digits"),
            (desk.InsurerId, "10.00", "TRF 3", theirs, "1.00", HttpStatusCode.Conflict, ""), (desk.InsurerId, "10.00", "TRF 3", Guid.NewGuid(), "1.00", HttpStatusCode.Conflict, ""), (Guid.NewGuid(), "10.00", "TRF 3", bill, "1.00", HttpStatusCode.NotFound, ""),
        })
        {
            using var refused = await M.NoteAsync(clerk, insurer, amount, reference, bills: (to, part));
            Assert.Equal((reference, part, status), (reference, part, refused.StatusCode));
            Assert.Contains(reason, await refused.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        }

        Assert.Equal((3, 2), ((await clerk.JsonAsync($"{M.Root}/bills")).GetArrayLength(), (await clerk.JsonAsync($"{M.Root}/received")).GetArrayLength()));
    }

    [Fact]
    public async Task Only_billing_of_the_same_clinic_sees_bills_and_no_initials_or_services_leave_the_insurance_desk()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var insurer = await Insurer.CreateAsync(factory);
        using var desk = await D.OpenAsync(factory, insurer.Clinic);
        using var other = await D.OpenAsync(factory);
        var world = new World(factory);
        using var billing = (await world.StaffAsync(desk.Clinic, StaffRole.ProviderClerk, ClinicDuties.Billing)).Client;
        using var front = (await world.StaffAsync(desk.Clinic, StaffRole.ProviderClerk, ClinicDuties.FrontDesk)).Client;
        using var insurance = (await world.StaffAsync(desk.Clinic, StaffRole.ProviderClerk, ClinicDuties.InsuranceDesk)).Client;
        var id = await desk.RecordedAsync(("initials", "QZX"), ("services", new[] { new { description = "Unusual fictional service", quantity = 1 } }), ("answeredBy", "Unusual Agent"));
        var bill = await M.BilledAsync(billing, id, "40000.00");
        var note = await M.NotedAsync(billing, desk.InsurerId, "1.00", "TRF 5", null, (bill, "1.00"));
        foreach (var path in new[] { "", "/records", "/bills", "/received" })
        {
            var text = (await billing.JsonAsync(M.Root + path)).GetRawText();
            Assert.DoesNotContain("QZX", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Unusual", text, StringComparison.Ordinal);
            foreach (var client in new[] { front, insurance, insurer.Admin })
            {
                Assert.Equal(HttpStatusCode.Forbidden, await client.StatusAsync(M.Root + path));
            }
        }

        Assert.DoesNotContain("F-1024", (await billing.JsonAsync(M.Root)).GetRawText(), StringComparison.Ordinal); // sums first
        Assert.Equal(HttpStatusCode.Forbidden, await billing.StatusAsync($"{D.Records}/{id}"));
        foreach (var client in new[] { front, insurance })
        {
            using var tried = await M.BillAsync(client, id, "1.00");
            Assert.Equal(HttpStatusCode.Forbidden, tried.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await M.TakeBackAsync(client, "received", note)).Status);
        }

        // Another clinic finds nothing, and cannot use anything of this one.
        Assert.Equal(0, (await other.Clerk.JsonAsync($"{M.Root}/records")).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await M.TakeBackAsync(other.Clerk, "bills", bill)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await M.TakeBackAsync(other.Clerk, "received", note)).Status);
        using var foreignBill = await M.BillAsync(other.Clerk, id, "1.00");
        using var foreignMoney = await M.NoteAsync(other.Clerk, desk.InsurerId, "1.00", "TRF 9");
        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (foreignBill.StatusCode, foreignMoney.StatusCode));
        Assert.Equal((1, "39999.00"), await M.OpenAsync(billing));
    }

    [Fact]
    public async Task Outside_reasons_and_answer_times_count_only_what_was_written_down_and_still_stands()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await D.OpenAsync(factory);
        var answered = DateTimeOffset.UtcNow.AddHours(-2);
        (string, object?)[] No(string? reason, double? hours) => [("answer", "No"), ("amount", null), ("validUntil", null), ("refusal", reason), ("answeredAt", answered), ("askedAt", hours is { } h ? answered.AddHours(-h) : null)];
        await desk.RecordedAsync(No("LimitReached", 2));
        await desk.RecordedAsync(No("LimitReached", 10));
        await desk.RecordedAsync(No(null, null));
        var partly = await desk.RecordedAsync(("answer", "Partly"), ("refusal", "PriceTooHigh"), ("answeredAt", answered), ("askedAt", answered.AddHours(-30)));
        Assert.Equal("PriceTooHigh", (await D.ReadAsync(desk.Clerk, partly)).GetProperty("refusal").GetString());
        var wrong = await desk.RecordedAsync(No("NotCovered", 500));
        var doubtful = await desk.RecordedAsync(No("NotCovered", 500));
        await D.SayAsync(desk.Clerk, wrong, "end");
        await D.SayAsync(desk.Clerk, doubtful, "doubt");

        var found = await desk.Clerk.JsonAsync(M.Root);
        Assert.Equal([("LimitReached", 2), ("PriceTooHigh", 1), (null, 1)], found.GetProperty("refusals").EnumerateArray()
            .Select(r => (r.GetProperty("reason").ValueKind is JsonValueKind.Null ? null : r.GetProperty("reason").GetString(), r.GetProperty("answers").GetInt32())));
        var time = found.GetProperty("answerTimes").EnumerateArray().Single();
        Assert.Equal((3, 1, 10d, 30d), (time.GetProperty("answers").GetInt32(), time.GetProperty("withoutDay").GetInt32(), Math.Round(time.GetProperty("medianHours").GetDouble(), 3), Math.Round(time.GetProperty("longestHours").GetDouble(), 3)));

        foreach (var (change, reason) in new ((string, object?)[], string)[]
        {
            ([("refusal", "Other")], "leave out the reason"), ([("askedAt", DateTimeOffset.UtcNow)], "asked before the answer"), ([("askedAt", DateTimeOffset.UtcNow.AddYears(-2))], "asked before the answer"),
        })
        {
            var refused = await desk.TryRecordAsync(desk.Facts(change));
            Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.Status);
            Assert.Contains(reason, refused.Text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Database_keeps_outside_bills_and_money_unchanged_without_our_code()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await D.OpenAsync(factory);
        using var other = await D.OpenAsync(factory);
        var clinic = desk.Clinic.Id;
        var (id, free, no) = (await desk.RecordedAsync(), await desk.RecordedAsync(), await desk.RecordedAsync(("answer", "No"), ("amount", null), ("validUntil", null)));
        var ended = await desk.RecordedAsync();
        await D.SayAsync(desk.Clerk, ended, "end");
        var bill = await M.BilledAsync(desk.Clerk, id, "100.00");
        var second = await M.BilledAsync(desk.Clerk, await desk.RecordedAsync(), "100.00");
        var foreignRecord = await other.RecordedAsync();
        var foreign = await M.BilledAsync(other.Clerk, foreignRecord, "100.00");
        var note = await M.NotedAsync(desk.Clerk, desk.InsurerId, "100.00", "TRF 9", null, (bill, "60.00"));
        var world = new World(factory);
        var (clerk, admin, stranger) = (await MemberPortalTests.UserIdAsync(desk.Clerk), await MemberPortalTests.UserIdAsync(desk.Admin), await MemberPortalTests.UserIdAsync(other.Clerk));
        var (_, front, _) = await world.StaffAsync(desk.Clinic, StaffRole.ProviderClerk, ClinicDuties.FrontDesk);
        var (_, insurance, _) = await world.StaffAsync(desk.Clinic, StaffRole.ProviderClerk, ClinicDuties.InsuranceDesk);
        var (_, billing, _) = await world.StaffAsync(desk.Clinic, StaffRole.ProviderClerk, ClinicDuties.Billing);
        string Bill(Guid record, Guid by, string day = "app.today()", string amount = "1") =>
            $"INSERT INTO app.outside_bills (id, provider_id, record_id, creation_key, amount, sent_on, noted_by, noted_at) VALUES (gen_random_uuid(), '{clinic}', '{record}', gen_random_uuid(), {amount}, {day}, '{by}', now())";
        string Money(Guid from, Guid by, string day = "app.today()") =>
            $"INSERT INTO app.outside_payments (id, provider_id, insurer_id, creation_key, amount, arrived_on, way, bills, noted_by, noted_at) VALUES (gen_random_uuid(), '{clinic}', '{from}', gen_random_uuid(), 1, {day}, 'Cheque', 1, '{by}', now())";
        string Part(Guid of) => $"INSERT INTO app.outside_payment_parts (id, payment_id, bill_id, amount) VALUES (gen_random_uuid(), '{note}', '{of}', 1)";
        string Back(string table, Guid of, Guid by, string more = "") => $"UPDATE app.{table} SET taken_back_by = '{by}', taken_back_at = now(), taken_back_reason = 'Fictional reason'{more} WHERE id = '{of}'";
        // A new note of one naira, and its part in the same step.
        string Both(Guid of, string part) => $"""
            WITH n AS (SELECT gen_random_uuid() AS id) SELECT set_config('test.note', n.id::text, true) FROM n;
            INSERT INTO app.outside_payments (id, provider_id, insurer_id, creation_key, amount, arrived_on, way, bills, noted_by, noted_at)
              VALUES (current_setting('test.note')::uuid, '{clinic}', '{desk.InsurerId}', gen_random_uuid(), 1, app.today(), 'Cheque', 1, '{clerk}', now());
            INSERT INTO app.outside_payment_parts (id, payment_id, bill_id, amount) VALUES (gen_random_uuid(), current_setting('test.note')::uuid, '{of}', {part})
            """;
        foreach (var possible in new[] { Bill(free, clerk), Money(desk.InsurerId, clerk), Both(second, "1"), Back("outside_bills", second, clerk) }) // and rolled back at once
        {
            await MemberPortalTests.AskAsync(clerk, clinic, possible);
        }

        foreach (var (who, where, state, sql) in new[]
        {
            (clerk, clinic, "ZC003", Bill(free, admin)), (clerk, clinic, "ZC003", Bill(free, clerk, "app.today() + 1")), (clerk, clinic, "ZC003", Bill(free, clerk, "app.today() - 1")), (clerk, clinic, "23514", Bill(free, clerk, amount: "0")),
            (clerk, clinic, "ZC003", Bill(no, clerk)), (clerk, clinic, "ZC003", Bill(ended, clerk)), (clerk, clinic, "ZC003", Bill(foreignRecord, clerk)), (clerk, clinic, "23505", Bill(id, clerk)),
            (clerk, clinic, "ZC003", Back("outside_bills", bill, clerk)), // money is noted for it
            (clerk, clinic, "ZC003", Back("outside_bills", second, admin)), (clerk, clinic, "42501", Back("outside_bills", second, clerk, ", amount = 1")), (clerk, clinic, "42501", "DELETE FROM app.outside_bills"),
            (clerk, clinic, "ZC003", Money(desk.InsurerId, admin)), (clerk, clinic, "ZC003", Money(other.InsurerId, clerk)), (clerk, clinic, "ZC003", Money(desk.InsurerId, clerk, "app.today() + 1")),
            (clerk, clinic, "42501", $"UPDATE app.outside_payments SET amount = 1 WHERE id = '{note}'"), (clerk, clinic, "42501", "DELETE FROM app.outside_payments"), (clerk, clinic, "ZC003", Back("outside_payments", note, admin)),
            (clerk, clinic, "ZC003", Part(second)), (clerk, clinic, "42501", "DELETE FROM app.outside_payment_parts"), (clerk, clinic, "42501", $"UPDATE app.outside_payment_parts SET amount = 1 WHERE payment_id = '{note}'"),
            (clerk, clinic, "ZC003", Both(second, "1.01")), (clerk, clinic, "ZC003", Both(foreign, "1")),
            (front.UserId, clinic, "42501", Bill(free, front.UserId)), (insurance.UserId, clinic, "42501", Money(desk.InsurerId, insurance.UserId)), (stranger, other.Clinic.Id, "ZC003", Bill(free, stranger)),
            (clerk, clinic, "42501", $"UPDATE app.outside_records SET refusal = 'Other' WHERE id = '{no}'"),
        })
        {
            try
            {
                await MemberPortalTests.RefusedAsync(who, where, state, sql);
            }
            catch (Exception problem) when (problem is Xunit.Sdk.XunitException)
            {
                Assert.Fail($"{sql}: {problem.Message}");
            }
        }

        // A stranger sees only the one bill of their own clinic, and nothing of this one.
        foreach (var (who, where, sees) in new[] { (billing.UserId, clinic, true), (front.UserId, clinic, false), (insurance.UserId, clinic, false) })
        {
            foreach (var from in new[] { "outside_bills", "outside_payments", "outside_payment_parts", "outside_money()", "outside_refusals()", "outside_answer_times()", "outside_bill_notes(10)", "outside_payment_notes(10)", $"outside_payment_lines(ARRAY['{note}'::uuid])" })
            {
                Assert.Equal((from, sees), (from, (long)(await MemberPortalTests.AskAsync(who, where, $"SELECT count(*) FROM app.{from}"))! > 0));
            }
        }

        foreach (var mine in new[] { $"outside_bills WHERE id = '{bill}'", $"outside_money() WHERE record_id = '{id}'", $"outside_bill_notes(10) WHERE id = '{bill}'", "outside_payments", "outside_payment_notes(10)", $"outside_payment_lines(ARRAY['{note}'::uuid])" })
        {
            Assert.Equal((mine, 0L), (mine, await MemberPortalTests.AskAsync(stranger, other.Clinic.Id, $"SELECT count(*) FROM app.{mine}")));
        }

        // Nothing else in the database reads these notes, and they read nothing about claims or payments here.
        Assert.Equal(0L, await A.OwnerAsync("""
            SELECT count(*) FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace WHERE n.nspname = 'app' AND p.prosrc ~ 'outside_(bills|payment)'
              AND p.proname NOT IN ('guard_outside_bill', 'guard_outside_payment', 'guard_outside_payment_part', 'outside_money', 'outside_bill_notes', 'outside_payment_notes', 'outside_payment_lines')
            """));
        Assert.Equal(0L, await A.OwnerAsync("""
            SELECT count(*) FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace WHERE n.nspname = 'app' AND p.proname ~ 'outside_(bill|payment|money|refusals|answer)'
              AND p.prosrc ~ 'app\.(claims|claim_|settlements|ledger_entries|authorizations|received_|benefit_)'
            """));
    }
}
