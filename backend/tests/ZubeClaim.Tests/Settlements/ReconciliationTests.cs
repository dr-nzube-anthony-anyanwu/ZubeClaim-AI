using ZubeClaim.Domain.Settlements;

namespace ZubeClaim.Tests.Settlements;

public sealed class ReconciliationTests
{
    [Fact]
    public void Every_kind_of_difference_is_found()
    {
        var ids = Enumerable.Range(0, 7).Select(_ => Guid.NewGuid()).ToArray();
        OurPayment Ours(int i, SettlementState state, string? reference = "R", decimal amount = 100m, SettlementKind kind = SettlementKind.Payment) =>
            new(ids[i], kind, state, amount, reference);
        ServicePayment Theirs(int i, decimal amount = 100m) => new(ids[i], SettlementKind.Payment, amount, "R");

        var (matched, differences) = Reconciliation.Compare(
            [
                Ours(0, SettlementState.Paid), Ours(1, SettlementState.Sending, null), Ours(2, SettlementState.Paid), Ours(3, SettlementState.Paid, amount: 90m),
                Ours(4, SettlementState.Prepared, null), Ours(5, SettlementState.Paid, kind: SettlementKind.Reversal),
            ],
            [Theirs(0), Theirs(1), Theirs(3), Theirs(5), Theirs(6)]);

        Assert.Equal(1, matched);
        Assert.Equal(
            [
                (ids[1], DifferenceKind.PaidButNotRecorded), (ids[2], DifferenceKind.RecordedButUnknownToService),
                (ids[3], DifferenceKind.AmountDiffers), (ids[5], DifferenceKind.AmountDiffers), (ids[6], DifferenceKind.UnknownToUs),
            ], differences.Select(d => (d.SettlementId, d.Kind)));
    }

    [Fact]
    public void Only_a_simulation_exists()
    {
        var services = typeof(Infrastructure.DependencyInjection).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.IsAssignableTo(typeof(Application.Settlements.IPaymentService)));
        Assert.Equal(nameof(Infrastructure.Settlements.SimulatedPaymentService), Assert.Single(services).Name);

        // Two network clients exist: the document reader, which reaches only this computer, and the language model,
        // which reaches one fixed address. Their own tests show both. Neither knows anything about payments.
        var clients = Directory.EnumerateFiles(Path.Combine(Support.Repository.Root, "backend", "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains("/obj/", StringComparison.Ordinal) && File.ReadAllText(f).Contains("HttpClient", StringComparison.Ordinal));
        Assert.Equal(["DependencyInjection.cs", "HttpDocumentReader.cs", "OpenRouterGateway.cs"], clients.Select(Path.GetFileName).Order());
    }
}
