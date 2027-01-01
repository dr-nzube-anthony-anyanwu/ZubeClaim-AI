using ZubeClaim.Domain;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Outside;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Outside;

public sealed class OutsideRuleTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly Guid Me = Guid.NewGuid();
    private static readonly OutsideInsurer Insurer = OutsideInsurer.Create(Guid.NewGuid(), "ZC-Fictional Paper Health", Me, Now);
    private static readonly OutsideFacts Good = new("F-1024", "A.O.", Support.Insurer.Today, OutsideAnswer.Yes, OutsideWay.Telephone, "Fictional Agent", Now.AddHours(-1), "PH-77", 40_000m, Support.Insurer.Today.AddDays(30));

    private static OutsideRecord Make(OutsideFacts facts, int services = 1) => OutsideRecord.Create(Insurer, Guid.NewGuid(), facts, services, Me, Now);

    [Theory]
    [InlineData("12345678901", true)]
    [InlineData("Call 0801 234 5678 1", false)] // twelve digits
    [InlineData("Call 0801 234 5678", true)]
    [InlineData("0801-234-5678", true)]
    [InlineData("Ref 1234567890", false)]
    [InlineData("Ref 123456789012", false)]
    [InlineData("PH-2026-000123", false)]
    public async Task What_looks_like_a_national_number_is_refused_by_our_code_and_by_the_database(string text, bool refused)
    {
        Assert.Equal(refused, OutsideText.LooksLikeNationalNumber(text));
        Assert.Equal(!refused, await AuthorizationDesk.OwnerAsync($"SELECT app.outside_text_ok('{text}')"));
    }

    [Theory]
    [InlineData("DEMO-AUTH-ABCDEFGHJK")]
    [InlineData("demo auth 1")]
    [InlineData("Code: Demo_Auth/77")]
    public async Task Our_own_codes_cannot_be_written_down_as_an_outside_answer(string text)
    {
        Assert.Throws<DomainRuleException>(() => Make(Good with { Reference = text }));
        Assert.Equal(false, await AuthorizationDesk.OwnerAsync($"SELECT app.outside_text_ok('{text}')"));
    }

    [Fact]
    public void Insurers_have_made_up_names()
    {
        foreach (var name in new[] { "Some Real Health", "zc-fictional x", "ZC-Fictional", "ZC-Fictional ", "My ZC-Fictional Health" })
        {
            Assert.Throws<DomainRuleException>(() => OutsideInsurer.Create(Guid.NewGuid(), name, Me, Now));
        }
    }

    [Fact]
    public void Facts_must_be_possible_and_hold_no_full_name()
    {
        Assert.Equal(("AO", OutsideState.Recorded, 1), (Make(Good).Initials, Make(Good).State, Make(Good).Version));
        _ = Make(Good with { Reference = null }); // some insurers give no number
        _ = Make(Good with { Answer = OutsideAnswer.No, Amount = 0, ValidUntil = null });
        var today = Support.Insurer.Today;
        foreach (var bad in new[]
        {
            Good with { PatientNumber = "Ada Obi" }, Good with { PatientNumber = "ADA" }, Good with { PatientNumber = "12345678901" }, Good with { Initials = "Adaobi" }, Good with { Initials = "" }, Good with { Initials = "A1" },
            Good with { AnsweredBy = "0801 234 5678" }, Good with { AnsweredBy = "" }, Good with { AnsweredAt = Now.AddHours(1) }, Good with { AnsweredAt = Now.AddDays(-91) },
            Good with { ServiceDate = today.AddDays(-91) }, Good with { ServiceDate = today.AddYears(1).AddDays(1) },
            Good with { Amount = 0 }, Good with { ValidUntil = null }, Good with { ValidUntil = today.AddDays(-2) }, Good with { ValidUntil = today.AddYears(2).AddDays(1) }, Good with { Amount = -1 }, Good with { Amount = 0.001m },
            Good with { Answer = OutsideAnswer.No }, Good with { Answer = OutsideAnswer.No, Amount = 0 },
        })
        {
            Assert.Throws<DomainRuleException>(() => Make(bad));
        }

        Assert.Throws<DomainRuleException>(() => Make(Good, 0));
        Assert.Throws<DomainRuleException>(() => Make(Good, 21));
    }

    [Fact]
    public void A_colleague_checks_and_every_way_needs_its_own_proof()
    {
        var colleague = Guid.NewGuid();
        void Check(OutsideRecord r, OutsideCheck how, string? who = null, DateTimeOffset? at = null, bool file = false, bool mine = false, Guid? by = null) => r.Check(how, who, at, file, mine, by ?? colleague, Now);
        Assert.Throws<DomainRuleException>(() => Check(Make(Good), OutsideCheck.LookedInPortal, by: Me));
        Assert.Throws<DomainRuleException>(() => Check(Make(Good), OutsideCheck.LookedInPortal, mine: true)); // added the document
        Assert.Throws<DomainRuleException>(() => Check(Make(Good), OutsideCheck.ComparedDocument));
        Assert.Throws<DomainRuleException>(() => Check(Make(Good), OutsideCheck.CalledBack));
        Assert.Throws<DomainRuleException>(() => Check(Make(Good), OutsideCheck.CalledBack, "Second Agent"));
        Assert.Throws<DomainRuleException>(() => Check(Make(Good), OutsideCheck.CalledBack, "Second Agent", Now.AddHours(-2))); // before the first answer
        Assert.Throws<DomainRuleException>(() => Check(Make(Good), OutsideCheck.CalledBack, "Second Agent", Now.AddHours(1)));
        Assert.Throws<DomainRuleException>(() => Check(Make(Good), OutsideCheck.LookedInPortal, "Second Agent", Now));
        var record = Make(Good);
        Check(record, OutsideCheck.CalledBack, "Second Agent", Now);
        Assert.Equal((OutsideState.Checked, 2, "Second Agent"), (record.State, record.Version, record.SpokeTo));
        Assert.Throws<ClaimConflictException>(() => Check(record, OutsideCheck.LookedInPortal));
        Assert.Throws<ClaimConflictException>(record.FilesChanged);
        record.Doubt("The amount is different.");
        Assert.Equal((OutsideState.Doubted, null, null), (record.State, record.CheckedHow, record.SpokeTo)); // the old check no longer counts
        record.FilesChanged();
        Check(record, OutsideCheck.ComparedDocument, file: true);
        record.End("The patient changed the insurer.");
        Assert.Throws<ClaimConflictException>(() => record.End("Again."));
        Assert.Throws<ClaimConflictException>(() => record.Doubt("Too late."));
        Assert.Throws<ClaimConflictException>(record.FilesChanged);
    }

    [Fact]
    public void A_file_name_that_holds_a_national_number_is_not_kept() =>
        Assert.Equal("document.pdf", OutsideFile.Create(Guid.NewGuid(), "12345678901.pdf", new FileKind(".pdf", "application/pdf"), 10, new byte[32], Me, Now).FileName);

    [Fact]
    public void A_bill_expects_the_smaller_amount_and_stands_between_care_and_today()
    {
        Assert.Equal((36_000m, 30_000m), (OutsideBill.Expected(50_000m, 36_000m), OutsideBill.Expected(30_000m, 36_000m)));
        var today = Support.Insurer.Today;
        OutsideBill Note(decimal amount, int sentDaysAgo) => OutsideBill.Note(Guid.NewGuid(), Guid.NewGuid(), today.AddDays(-5), Guid.NewGuid(), amount, today.AddDays(-sentDaysAgo), Me, Now);
        foreach (var (reason, impossible) in new (string, Action)[]
        {
            ("Enter the amount", () => Note(0m, 1)), ("two decimal places", () => Note(1.001m, 1)), ("day of care", () => Note(1m, 6)), ("day of care", () => Note(1m, -1)),
        })
        {
            Assert.Contains(reason, Assert.Throws<DomainRuleException>(impossible).Message, StringComparison.Ordinal);
        }

        var bill = Note(1m, 5);
        Assert.Throws<ClaimConflictException>(() => bill.TakeBack("Wrong amount.", hasMoney: true, Me, Now));
        bill.TakeBack("Wrong amount.", hasMoney: false, Me, Now);
        Assert.Throws<ClaimConflictException>(() => bill.TakeBack("Wrong amount.", hasMoney: false, Me, Now));
    }
}
