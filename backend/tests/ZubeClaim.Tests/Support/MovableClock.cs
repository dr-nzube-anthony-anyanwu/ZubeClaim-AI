using System.Diagnostics;

namespace ZubeClaim.Tests.Support;

/// <summary>A clock that a test moves. Otherwise it runs steadily: the computer's own clock can jump back, and that would move the test's borders.</summary>
public sealed class MovableClock : TimeProvider
{
    private readonly DateTimeOffset _start = DateTimeOffset.UtcNow;
    private readonly long _started = Stopwatch.GetTimestamp();
    private TimeSpan _offset;

    public void Advance(TimeSpan time) => _offset += time;
    public override DateTimeOffset GetUtcNow() => _start + Stopwatch.GetElapsedTime(_started) + _offset;
}
