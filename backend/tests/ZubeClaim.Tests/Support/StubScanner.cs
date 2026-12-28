using ZubeClaim.Application.Claims;

namespace ZubeClaim.Tests.Support;

public sealed class StubScanner : IVirusScanner
{
    public ScanAnswer Answer { get; set; } = ScanAnswer.Clean;

    public Task<ScanAnswer> ScanAsync(ReadOnlyMemory<byte> content, CancellationToken cancellationToken) => Task.FromResult(Answer);
}
