using System.Globalization;
using System.Text.Json;
using ZubeClaim.Domain.Claims;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Intelligence;
using ZubeClaim.Tests.Support;

namespace ZubeClaim.Tests.Intelligence;

public sealed class HintRuleTests
{
    /// <summary>The evaluation used the Python rules. This shows that the rules people see are the same ones.</summary>
    [Fact]
    public void Rules_and_numbers_are_the_same_as_in_the_evaluation()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Root, "ai-services", "contract", "hint-cases.json")));
        var limit = Amount(file.RootElement.GetProperty("limit"));
        Assert.Equal(HintRules.Version, file.RootElement.GetProperty("rules").GetString());
        var cases = file.RootElement.GetProperty("cases").EnumerateArray().ToList();
        Assert.True(cases.Count >= 40);
        foreach (var one in cases)
        {
            var claim = Read(one.GetProperty("claim"));
            var earlier = one.GetProperty("earlier").EnumerateArray().Select(Read).ToList();
            Assert.Equal(one.GetProperty("hints").EnumerateObject().Select(h => $"{h.Name}:{h.Value.GetString()}").Order(),
                HintRules.Find(claim, earlier, limit).Select(h => $"{h.Kind}:{h.Strength}").Order());
            var numbers = JsonSerializer.SerializeToElement(HintRules.Measure(claim, earlier, limit), JsonSerializerOptions.Web);
            foreach (var expected in one.GetProperty("features").EnumerateObject())
            {
                Assert.Equal(expected.Value.GetDouble(), numbers.GetProperty(expected.Name).GetDouble(), 9);
            }
        }

        var kinds = cases.SelectMany(c => c.GetProperty("hints").EnumerateObject().Select(h => h.Name)).ToHashSet();
        Assert.Equal(7, kinds.Count); // every rule appears at least once
    }

    [Fact]
    public void Missing_or_unclear_values_are_never_a_difference()
    {
        foreach (var status in new[] { ValueStatus.NotFound, ValueStatus.Unclear })
        {
            var reading = Reading(new ReadValue(ValueName.MemberNumber, status, null, null, null, null));
            Assert.Null(DocumentComparison.Hint(reading, Claimed));
            Assert.Equal(Agreement.NotInDocument, DocumentComparison.Compare(reading.Values[0], Claimed));
        }
    }

    [Theory]
    [InlineData(ValueName.MemberNumber, "SYN-MEM-0002", false, HintStrength.Strong)]
    [InlineData(ValueName.MemberNumber, "SYN-MEM-0002", true, HintStrength.Notice)] // read from a picture: may be a misreading
    [InlineData(ValueName.Total, "14000.00", false, HintStrength.Strong)] // the bill is lower than the claim
    [InlineData(ValueName.Total, "16000.00", false, HintStrength.Notice)]
    [InlineData(ValueName.ServiceDate, "2026-12-02", false, HintStrength.Notice)]
    [InlineData(ValueName.ClinicName, "Another Clinic", false, HintStrength.Notice)]
    public void Difference_is_strong_only_for_another_person_or_a_lower_bill(ValueName name, string value, bool picture, HintStrength expected)
    {
        var hint = DocumentComparison.Hint(Reading(new ReadValue(name, ValueStatus.Found, value, 1, "words", 0.95), picture), Claimed);
        Assert.Equal((HintKind.DocumentDiffers, expected, name.ToString()), (hint!.Kind, hint.Strength, hint.Detail));
    }

    [Theory]
    [InlineData(ValueName.MemberNumber, "syn mem 0001")]
    [InlineData(ValueName.ClinicName, "ZC FICTIONAL EYE CLINIC")]
    [InlineData(ValueName.Total, "15000")]
    [InlineData(ValueName.ServiceDate, "2026-12-01")]
    public void Different_spelling_of_the_same_value_agrees(ValueName name, string value) =>
        Assert.Null(DocumentComparison.Hint(Reading(new ReadValue(name, ValueStatus.Found, value, 1, "words", 1)), Claimed));

    [Fact]
    public void Unreadable_document_is_only_a_notice() =>
        Assert.Equal(HintStrength.Notice, DocumentComparison.Hint(new Reading(ReadingStatus.TooManyPages, 0, false, "t", []), Claimed)!.Strength);

    private static readonly ClaimedValues Claimed = new("ZC-Fictional Eye Clinic", "SYN-MEM-0001", new DateOnly(2026, 12, 1), 15000m, [new HintItem("CONSULT", 1, 15000m, 15000m)]);

    private static Reading Reading(ReadValue value, bool picture = false) => new(ReadingStatus.Read, 1, picture, "reader-1", [value]);

    private static HintClaim Read(JsonElement claim) => new(Guid.NewGuid(), claim.GetProperty("clinic").GetString()!,
        DateOnly.ParseExact(claim.GetProperty("day").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture), Amount(claim.GetProperty("expected")),
        [.. claim.GetProperty("items").EnumerateArray().Select(i => new HintItem(i.GetProperty("code").GetString()!, i.GetProperty("quantity").GetInt32(),
            Amount(i.GetProperty("unitPrice")), Amount(i.GetProperty("planPrice")),
            i.TryGetProperty("eye", out var eye) ? Enum.Parse<EyeSide>(eye.GetString()!) : EyeSide.NotStated, i.TryGetProperty("part", out var part) ? Enum.Parse<GlassesPart>(part.GetString()!) : GlassesPart.None))]);

    private static decimal Amount(JsonElement text) => decimal.Parse(text.GetString()!, CultureInfo.InvariantCulture);
}
