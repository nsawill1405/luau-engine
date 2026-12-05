using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class RemoteInterpolatorTests
{
    [Fact]
    public void GapHoldInsertionKeepsStationaryEntityStillUntilLastGlobalTick()
    {
        var interpolator = new RemoteInterpolator(new InterpolationSettings(DelayTicks: 1));
        var transform = new TransformComponent();
        Receive(interpolator, 3, CreateEntry(1, 0.0));
        Receive(interpolator, 6, CreateEntry(1, 0.0));
        Receive(interpolator, 9, CreateEntry(1, 0.0));
        Receive(interpolator, 12);
        Receive(interpolator, 15);
        Receive(interpolator, 18);

        interpolator.Advance(15.5, _ => transform);
        Assert.Equal(17.5, interpolator.RenderTick, precision: 5);
        Assert.Equal(0.0, transform.Position.X, precision: 5);

        Receive(interpolator, 21, CreateEntry(1, 3.0));
        interpolator.Advance(2.0, _ => transform);
        Assert.Equal(19.5, interpolator.RenderTick, precision: 5);
        Assert.Equal(1.5, transform.Position.X, precision: 5);
    }

    [Fact]
    public void SameTickPacketsKeepPreviousDistinctTickForGapInsertion()
    {
        var interpolator = new RemoteInterpolator(new InterpolationSettings(DelayTicks: 1));
        var transform = new TransformComponent();
        Receive(interpolator, 3, CreateEntry(1, 0.0));
        Receive(interpolator, 6);
        Receive(interpolator, 9, CreateEntry(2, 0.0));
        Receive(interpolator, 9, CreateEntry(1, 3.0));

        interpolator.Advance(5.5, networkId => networkId == 1 ? transform : null);

        Assert.Equal(7.5, interpolator.RenderTick, precision: 5);
        Assert.Equal(1.5, transform.Position.X, precision: 5);
    }

    [Fact]
    public void ClockInitializesOnFirstSnapshot()
    {
        var interpolator = new RemoteInterpolator(new InterpolationSettings(DelayTicks: 6));

        Receive(interpolator, 10, CreateEntry(1, 0.0));

        Assert.Equal(4.0, interpolator.RenderTick, precision: 5);
    }

    [Fact]
    public void ClockResetsWhenItCatchesUpToNewestSnapshot()
    {
        var interpolator = new RemoteInterpolator(new InterpolationSettings(DelayTicks: 6));
        Receive(interpolator, 10, CreateEntry(1, 0.0));

        interpolator.Advance(7.0, _ => null);

        Assert.Equal(4.0, interpolator.RenderTick, precision: 5);
    }

    [Fact]
    public void ClockResetsWhenItFallsFarBehindNewestSnapshot()
    {
        var interpolator = new RemoteInterpolator(new InterpolationSettings(DelayTicks: 6));
        Receive(interpolator, 10, CreateEntry(1, 0.0));
        Receive(interpolator, 20, CreateEntry(1, 1.0));

        interpolator.Advance(0.0, _ => null);

        Assert.Equal(14.0, interpolator.RenderTick, precision: 5);
    }

    private static TransformSnapshotEntry CreateEntry(uint networkId, double x)
    {
        return new TransformSnapshotEntry(
            networkId,
            new Vector3(x, 0.0, 0.0),
            Vector3.Zero,
            Vector3.One);
    }

    private static void Receive(
        RemoteInterpolator interpolator,
        uint tick,
        params TransformSnapshotEntry[] entries)
    {
        interpolator.ReceiveSnapshot(new TransformSnapshot(tick, 0, entries), entries);
    }
}
