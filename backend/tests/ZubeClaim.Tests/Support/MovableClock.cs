namespace ZubeClaim.Tests.Support;

public sealed class MovableClock : TimeProvider
{
    private TimeSpan _offset;

    public void Advance(TimeSpan time) => _offset += time;
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + _offset;
}
