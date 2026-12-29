using ZubeClaim.Application.Intelligence;
using ZubeClaim.Domain.Intelligence;

namespace ZubeClaim.Tests.Support;

/// <summary>Stands in for the reading service. Null means "the service is off".</summary>
public sealed class StubReader : IDocumentReader
{
    public Reading? Answer { get; set; }
    public LearnedScore? Score { get; set; } = new("test-model", 0.1, false, []);
    public List<HintFeatures> Seen { get; } = [];
    public int Reads { get; private set; }

    public Task<Reading?> ReadAsync(byte[] content, CancellationToken cancellationToken)
    {
        Reads++;
        return Task.FromResult(Answer);
    }

    public Task<LearnedScore?> ScoreAsync(HintFeatures features, CancellationToken cancellationToken)
    {
        Seen.Add(features);
        return Task.FromResult(Score);
    }
}
