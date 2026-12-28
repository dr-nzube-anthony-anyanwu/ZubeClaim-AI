using System.Net;
using Microsoft.EntityFrameworkCore;
using ZubeClaim.Infrastructure.Settlements;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Settlements;

public sealed class SettlementTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Approved_claim_is_paid_once_by_two_people_and_the_ledger_balances()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var claim = await desk.ApprovedAsync();
        Assert.Equal("13500.00", Assert.Single((await desk.First.JsonAsync("/api/v1/settlements/payable")).EnumerateArray()).GetProperty("amount").GetString());

        var payment = await desk.PreparedAsync(claim);
        Assert.Equal(0, (await desk.First.JsonAsync("/api/v1/settlements/payable")).GetArrayLength());
        using (var twice = await desk.Second.PostAsync("/api/v1/settlements", new { claimId = claim }))
        {
            Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        }

        await FinanceDesk.StepAsync(desk.First, payment, "authorize", HttpStatusCode.UnprocessableEntity); // the preparer may not
        Assert.Equal((0, 0m), await desk.ServiceBooksAsync());
        Assert.Equal("Paid", await FinanceDesk.StepAsync(desk.Second, payment, "authorize"));
        await FinanceDesk.StepAsync(desk.Second, payment, "authorize", HttpStatusCode.Conflict);
        await FinanceDesk.StepAsync(desk.Second, payment, "cancel", HttpStatusCode.Conflict);

        Assert.Equal((1, 13_500m), await desk.ServiceBooksAsync());
        Assert.Equal(("13500.00", "-13500.00", "0.00"), await desk.LedgerAsync());
        var seen = await desk.Claims.Clerk.JsonAsync($"/api/v1/claims/{claim}");
        Assert.Equal("Settled", seen.GetProperty("state").GetString());
        var paid = Assert.Single(seen.GetProperty("payments").EnumerateArray());
        Assert.StartsWith(SimulatedPaymentService.ReferencePrefix, paid.GetProperty("reference").GetString(), StringComparison.Ordinal);
        Assert.Equal((1, 0), await CountsAsync(desk));
    }

    [Fact]
    public async Task Five_people_authorizing_at_once_pay_once()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var payment = await desk.PreparedAsync(await desk.ApprovedAsync());

        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => desk.Second.PostAsync($"/api/v1/settlements/{payment}/authorize")));

        Assert.Equal(1, answers.Count(a => a.StatusCode is HttpStatusCode.OK));
        Assert.Equal(4, answers.Count(a => a.StatusCode is HttpStatusCode.Conflict));
        Assert.Equal((1, 13_500m), await desk.ServiceBooksAsync());
        Assert.Equal(("13500.00", "-13500.00", "0.00"), await desk.LedgerAsync());
        foreach (var answer in answers)
        {
            answer.Dispose();
        }
    }

    [Fact]
    public async Task Five_people_preparing_at_once_create_one_payment()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var claim = await desk.ApprovedAsync();
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(i =>
            (i % 2 == 0 ? desk.First : desk.Second).PostAsync("/api/v1/settlements", new { claimId = claim })));
        Assert.Equal(1, answers.Count(a => a.StatusCode is HttpStatusCode.Created));
        Assert.Equal(1, (await desk.First.JsonAsync("/api/v1/settlements")).GetArrayLength());
        foreach (var answer in answers)
        {
            answer.Dispose();
        }
    }

    [Fact]
    public async Task Lost_answer_is_looked_up_and_never_paid_again()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var claim = await desk.ApprovedAsync("1000.86"); // the insurer pays 900.77: paid, but the answer is lost
        var payment = await desk.PreparedAsync(claim);

        Assert.Equal("Sending", await FinanceDesk.StepAsync(desk.Second, payment, "authorize"));
        await FinanceDesk.StepAsync(desk.Second, payment, "authorize", HttpStatusCode.Conflict); // no second attempt
        await FinanceDesk.StepAsync(desk.First, payment, "cancel", HttpStatusCode.Conflict);
        Assert.Equal(("0.00", "0.00", "0.00"), await desk.LedgerAsync());
        Assert.Equal("PaidButNotRecorded", Assert.Single((await desk.ReconcileAsync()).GetProperty("differences").EnumerateArray()).GetProperty("kind").GetString());

        Assert.Equal("Paid", await FinanceDesk.StepAsync(desk.First, payment, "check"));
        Assert.Equal("Paid", await FinanceDesk.StepAsync(desk.First, payment, "check")); // checking again changes nothing
        Assert.Equal((1, 900.77m), await desk.ServiceBooksAsync());
        Assert.Equal(("900.77", "-900.77", "0.00"), await desk.LedgerAsync());
        Assert.Equal((1, 0), await CountsAsync(desk));
    }

    [Fact]
    public async Task Service_that_is_down_leaves_the_payment_open_until_it_is_certain_nothing_was_paid()
    {
        var clock = new MovableClock();
        await using var factory = new ApiFactory { RealDatabase = true, Clock = clock };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var claim = await desk.ApprovedAsync();
        var payment = await desk.PreparedAsync(claim);
        factory.Payments.IsDown = true;
        Assert.Equal("Sending", await FinanceDesk.StepAsync(desk.Second, payment, "authorize"));
        Assert.DoesNotContain("CANARY", factory.Logs.AllText, StringComparison.Ordinal);

        factory.Payments.IsDown = false;
        Assert.Equal("Sending", await FinanceDesk.StepAsync(desk.First, payment, "check")); // it might still be on its way
        clock.Advance(SettlementService.OnItsWay + TimeSpan.FromSeconds(1));
        Assert.Equal("Failed", await FinanceDesk.StepAsync(desk.First, payment, "check")); // now we are sure
        Assert.Equal("Paid", await FinanceDesk.StepAsync(desk.Second, payment, "authorize"));
        Assert.Equal((1, 13_500m), await desk.ServiceBooksAsync());
        Assert.Equal(("13500.00", "-13500.00", "0.00"), await desk.LedgerAsync());
    }

    [Fact]
    public async Task Refused_payment_can_be_tried_again_with_the_same_key()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var claim = await desk.ApprovedAsync("1000.14"); // the insurer pays 900.13: refused the first time
        var payment = await desk.PreparedAsync(claim);

        Assert.Equal("Failed", await FinanceDesk.StepAsync(desk.Second, payment, "authorize"));
        Assert.Equal("SettlementFailed", await ClaimDesk.StateAsync(desk.First, claim));
        Assert.Equal((0, 0m), await desk.ServiceBooksAsync());
        await FinanceDesk.StepAsync(desk.First, payment, "authorize", HttpStatusCode.UnprocessableEntity); // still not the preparer
        Assert.Equal("Paid", await FinanceDesk.StepAsync(desk.Second, payment, "authorize"));
        Assert.Equal((1, 900.13m), await desk.ServiceBooksAsync());
        Assert.Equal("Settled", await ClaimDesk.StateAsync(desk.First, claim));
    }

    [Fact]
    public async Task Reversal_needs_two_people_and_keeps_the_original()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var claim = await desk.ApprovedAsync();
        var payment = await desk.PreparedAsync(claim);
        await FinanceDesk.StepAsync(desk.First, payment, "reverse", HttpStatusCode.Conflict); // nothing paid yet
        await FinanceDesk.StepAsync(desk.Second, payment, "authorize");

        await FinanceDesk.StepAsync(desk.Second, payment, "reverse", HttpStatusCode.Created);
        await FinanceDesk.StepAsync(desk.First, payment, "reverse", HttpStatusCode.Conflict); // one reversal per payment
        var reversal = (await desk.First.JsonAsync("/api/v1/settlements")).EnumerateArray()
            .Single(s => s.GetProperty("kind").GetString() == "Reversal").GetProperty("id").GetGuid();
        await FinanceDesk.StepAsync(desk.Second, reversal, "authorize", HttpStatusCode.UnprocessableEntity);
        Assert.Equal("Paid", await FinanceDesk.StepAsync(desk.First, reversal, "authorize"));
        await FinanceDesk.StepAsync(desk.First, reversal, "reverse", HttpStatusCode.Conflict); // a reversal cannot be reversed

        Assert.Equal(("0.00", "0.00", "0.00"), await desk.LedgerAsync());
        Assert.Equal(4, (await desk.First.JsonAsync("/api/v1/ledger")).GetProperty("entries").GetArrayLength());
        Assert.Equal("Reversed", await ClaimDesk.StateAsync(desk.Claims.Clerk, claim));
        Assert.Equal((2, 0), await CountsAsync(desk));
        await using var database = World.SetupDatabase();
        Assert.False(await database.BenefitReservations.AnyAsync(r => r.ClaimId == claim && r.ReleasedAt == null, Cancel)); // the yearly limit is free again
    }

    [Fact]
    public async Task Partly_approved_claim_waits_for_the_clinic_or_fourteen_days()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var claims = new List<Guid>();
        for (var i = 0; i < 2; i++)
        {
            var id = await desk.Claims.UnderReviewAsync(ClaimDesk.Line(price: "20000.00"));
            using var decided = await ClaimDesk.DecideAsync(desk.Claims.Reviewer, id, "PriceAbovePlan", "Above the plan's price.", "15000.00");
            claims.Add(id);
        }

        Assert.Equal(0, (await desk.First.JsonAsync("/api/v1/settlements/payable")).GetArrayLength());
        using (var early = await desk.First.PostAsync("/api/v1/settlements", new { claimId = claims[0] }))
        {
            Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        }

        await ClaimDesk.StepAsync(desk.Claims.Clerk, claims[0], "accept");
        await ClaimDesk.StepAsync(desk.Claims.Clerk, claims[0], "accept", HttpStatusCode.Conflict);
        await ClaimDesk.StepAsync(desk.Claims.Clerk, claims[0], "appeal", HttpStatusCode.Conflict); // accepted means accepted
        await using (var database = World.SetupDatabase())
        {
            foreach (var (days, payable) in new[] { (13.9, 1), (14.1, 2) })
            {
                var then = DateTimeOffset.UtcNow.AddDays(-days);
                await database.ClaimDecisions.Where(d => d.ClaimId == claims[1]).ExecuteUpdateAsync(set => set.SetProperty(d => d.DecidedAt, then), Cancel);
                Assert.Equal(payable, (await desk.First.JsonAsync("/api/v1/settlements/payable")).GetArrayLength());
            }
        }

        // Once a payment is prepared, an appeal is too late.
        await desk.PreparedAsync(claims[1]);
        await ClaimDesk.StepAsync(desk.Claims.Clerk, claims[1], "appeal", HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Cancelled_preparation_can_be_prepared_again()
    {
        await using var factory = new ApiFactory { RealDatabase = true };
        using var desk = await FinanceDesk.OpenAsync(factory);
        var claim = await desk.ApprovedAsync();
        var first = await desk.PreparedAsync(claim);
        await FinanceDesk.StepAsync(desk.First, first, "cancel", HttpStatusCode.NoContent);
        Assert.Equal("Approved", await ClaimDesk.StateAsync(desk.First, claim));
        await FinanceDesk.StepAsync(desk.Second, first, "authorize", HttpStatusCode.Conflict);
        var second = await desk.PreparedAsync(claim);
        Assert.Equal("Paid", await FinanceDesk.StepAsync(desk.Second, second, "authorize"));
        Assert.Equal((1, 13_500m), await desk.ServiceBooksAsync());
    }

    private static async Task<(int Matched, int Different)> CountsAsync(FinanceDesk desk)
    {
        var result = await desk.ReconcileAsync();
        return (result.GetProperty("matched").GetInt32(), result.GetProperty("differences").GetArrayLength());
    }
}
