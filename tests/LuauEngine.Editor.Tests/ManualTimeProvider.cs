namespace LuauEngine.Editor.Tests;

// a clock the test winds by hand: timestamps are raw ticks so elapsed math is exact
internal sealed class ManualTimeProvider : TimeProvider
{
    // starts at 100 seconds so timestamp zero keeps meaning "never happened" downstream
    private long _now = 100 * TimeSpan.TicksPerSecond;

    public void Advance(TimeSpan duration)
    {
        _now += duration.Ticks;
    }

    public override long GetTimestamp()
    {
        return _now;
    }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow()
    {
        return new DateTimeOffset(_now, TimeSpan.Zero);
    }
}
