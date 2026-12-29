using ZubeClaim.Domain.Assistants;
using ZubeClaim.Domain.Coverage;
using ZubeClaim.Domain.Intelligence;

namespace ZubeClaim.Infrastructure.Assistants;

/// <summary>Made-up claims for measuring summaries. The same number always gives the same claims.</summary>
public static class SummaryExamples
{
    private static readonly (string Code, decimal Price)[] Services =
        [("CONSULT", 15_000m), ("REFRACT", 9_000m), ("LABTEST", 12_500m), ("XRAY", 28_000m), ("PHYSIO", 11_000m), ("SCAN", 62_000m), ("CATARACT", 270_000m), ("COSMETIC", 60_000m)];

    public static IReadOnlyList<SummaryCase> Make(int count)
    {
        // Our own small generator, because System.Random may change between .NET versions.
        ulong state = 42;
        int Next(int below)
        {
            state = (state * 6364136223846793005UL) + 1442695040888963407UL;
            return (int)((state >> 33) % (ulong)below);
        }

        List<SummaryCase> cases = [];
        for (var n = 0; n < count; n++)
        {
            List<SummaryLine> lines = [];
            for (var i = 0; i <= Next(n % 5 == 4 ? 6 : 3); i++)
            {
                var (code, price) = Services[Next(Services.Length)];
                if (lines.Any(l => l.Label == code))
                {
                    continue;
                }

                var claimed = price * (100 + (10 * Next(8)) - 10) / 100;
                lines.Add(Next(12) == 0 ? new SummaryLine($"Unlisted service {lines.Count(l => l.PlanPrice is null) + 1}", 1, claimed, null, CoverageOutcome.Unknown, CoverageReason.ServiceNotListed)
                    : code == "COSMETIC" ? new SummaryLine(code, 1, claimed, price, CoverageOutcome.NotCovered, CoverageReason.ServiceNotCovered)
                    : Next(15) == 0 ? new SummaryLine(code, 1, claimed, price, CoverageOutcome.NotCovered, CoverageReason.WaitingPeriod)
                    : new SummaryLine(code, 1 + Next(2), claimed, price, CoverageOutcome.Covered, CoverageReason.None));
            }

            var documents = Enumerable.Range(0, Next(4)).Select(_ => Next(8) switch
            {
                0 => new SummaryDocument(ReadingStatus.Unreadable, [], [], []),
                1 => new SummaryDocument(null, [], [], []),
                2 or 3 => new SummaryDocument(ReadingStatus.Read, [Next(2) == 0 ? ValueName.MemberNumber : ValueName.Total], [ValueName.ClinicName], [lines[0].Label]),
                _ => new SummaryDocument(ReadingStatus.Read, [], Next(3) == 0 ? [ValueName.ServiceDate] : [], [.. lines.Select(l => l.Label)]),
            }).ToList();
            var expected = lines.Where(l => l.Outcome is CoverageOutcome.Covered).Sum(l => Math.Min(l.UnitPrice, l.PlanPrice!.Value) * l.Quantity * 0.9m);
            var highest = lines.Where(l => l.PlanPrice is not null).Select(l => l.UnitPrice / l.PlanPrice!.Value).DefaultIfEmpty().Max();
            var hints = Enum.GetValues<HintKind>().Where(_ => Next(9) == 0)
                .Where(k => (k is not HintKind.JustBelowSecondApproval || expected is >= 225_000m and <= 250_000m) && (k is not HintKind.PriceFarAbovePlan || highest >= 1.5m)
                    && (k is not (HintKind.DocumentDiffers or HintKind.DocumentNotReadable)))
                .Select(k => new SummaryHint(k, k is HintKind.SameBillTwice or HintKind.SplitBill ? HintStrength.Strong : HintStrength.Notice, Next(3) == 0)).ToList();
            cases.Add(new SummaryCase(lines, lines.Sum(l => l.UnitPrice * l.Quantity), expected, Next(8) == 0 ? 10_000m : 480_000m, 250_000m, Next(50), 1 + (Next(6) == 0 ? 1 : 0),
                Next(9) == 0 ? 9_000m : null, documents, hints, false));
        }

        return cases;
    }

    public static IEnumerable<(FactKind, string, bool)> Look(SummaryCase c) =>
        [.. FactAssistants.Claim(c), .. FactAssistants.Eligibility(c), .. FactAssistants.Validation(c), .. FactAssistants.Documentation(c), .. FactAssistants.Documents(c), .. FactAssistants.Risk(c)];
}
