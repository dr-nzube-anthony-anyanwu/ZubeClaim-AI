using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Receipts;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Receipts;

/// <summary>Plain rules about money that arrived (ADR-043). No database.</summary>
public sealed class ReceivedRuleTests
{
    private static readonly DateOnly Today = Insurer.Today;
    private static readonly (Guid Clinic, Guid Insurer, Guid Person) Who = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    private static (ReceivedPayment Payment, IReadOnlyList<ReceivedPart> Parts) Note(decimal amount, int daysAgo = 0, string? reference = "TRF 1", params (Guid, decimal)[] parts) =>
        ReceivedPayment.Note(Who.Clinic, Who.Insurer, Guid.NewGuid(), new ReceivedFacts(amount, Today.AddDays(-daysAgo), ReceivedWay.BankTransfer, reference), parts, Who.Person, DateTimeOffset.UtcNow);

    [Theory]
    [InlineData(-1, MoneyAge.UpTo30)]
    [InlineData(0, MoneyAge.UpTo30)]
    [InlineData(30, MoneyAge.UpTo30)]
    [InlineData(31, MoneyAge.UpTo60)]
    [InlineData(60, MoneyAge.UpTo60)]
    [InlineData(61, MoneyAge.UpTo90)]
    [InlineData(90, MoneyAge.UpTo90)]
    [InlineData(91, MoneyAge.Over90)]
    public void Age_changes_exactly_at_its_edges(int days, MoneyAge expected) => Assert.Equal(expected, UnpaidClaims.Age(Today.AddDays(-days), Today));

    [Fact]
    public void Comparing_says_what_differs_by_how_much_and_since_when()
    {
        var (paid, arrived) = (Today.AddDays(-5), Today.AddDays(-2));
        Assert.Equal(new MoneyDifference(MoneyDifferenceKind.TooLittle, 500m, arrived), UnpaidClaims.Compare(13_500m, 13_000m, paid, arrived));
        Assert.Equal(new MoneyDifference(MoneyDifferenceKind.NothingArrived, 13_500m, paid), UnpaidClaims.Compare(13_500m, 0m, paid, null));
        Assert.Equal(new MoneyDifference(MoneyDifferenceKind.TooMuch, 0.01m, arrived), UnpaidClaims.Compare(13_500m, 13_500.01m, paid, arrived));
        Assert.Equal(new MoneyDifference(MoneyDifferenceKind.TooMuch, 100m, arrived), UnpaidClaims.Compare(0m, 100m, null, arrived)); // nothing was agreed
        Assert.Null(UnpaidClaims.Compare(13_500m, 13_500m, paid, arrived));
        Assert.Null(UnpaidClaims.Compare(13_500m, 0m, null, null)); // agreed, but the insurer has not paid yet
    }

    [Fact]
    public void A_note_must_be_possible_and_its_claims_fit_into_the_money()
    {
        var (one, two) = (Guid.NewGuid(), Guid.NewGuid());
        var (payment, parts) = Note(100m, 730, "  ", (one, 60m), (two, 40m));
        Assert.Equal((2, 2, (string?)null), (payment.Claims, parts.Count, payment.Reference));
        // Each one is refused for its own reason. Without the reason, a test can pass although its rule is gone.
        foreach (var (reason, impossible) in new (string, Action)[]
        {
            ("Enter how much", () => Note(0m)), ("two decimal places", () => Note(-1m)), ("two decimal places", () => Note(1.001m)),
            ("last two years", () => Note(1m, -1)), ("last two years", () => Note(1m, 731)),
            ("add up to more", () => Note(100m, parts: [(one, 60m), (two, 40.01m)])), ("each claim once", () => Note(100m, parts: [(one, 1m), (one, 1m)])), ("each claim once", () => Note(100m, parts: [(one, 0m)])),
            ("each claim once", () => Note(1000m, parts: [.. Enumerable.Range(0, 101).Select(_ => (Guid.NewGuid(), 1m))])),
            ("11 digits", () => Note(1m, 0, "call 0801 234 5678")), ("DEMO-AUTH", () => Note(1m, 0, "DEMO-AUTH-ABC")), ("2 to 60", () => Note(1m, 0, "a")),
        })
        {
            Assert.Contains(reason, Assert.Throws<DomainRuleException>(impossible).Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_same_money_is_noticed_by_its_reference_or_by_its_day()
    {
        var first = Note(100m, 3).Payment;
        Assert.True(first.LooksLike(Note(100m, 1, "trf 1").Payment)); // the same reference on another day
        Assert.False(first.LooksLike(Note(100m, 3, "TRF 2").Payment));
        Assert.False(first.LooksLike(Note(101m, 3).Payment));
        Assert.True(first.LooksLike(Note(100m, 3, null).Payment)); // without a reference the day decides
        Assert.False(first.LooksLike(Note(100m, 2, null).Payment));
        first.TakeBack("Typed by mistake.", Who.Person, DateTimeOffset.UtcNow);
        Assert.False(first.LooksLike(Note(100m, 3).Payment));
        Assert.Throws<ClaimConflictException>(() => first.TakeBack("Again.", Who.Person, DateTimeOffset.UtcNow));
    }
}
