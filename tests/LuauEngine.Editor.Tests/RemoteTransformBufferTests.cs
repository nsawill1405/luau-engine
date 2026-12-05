using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class RemoteTransformBufferTests
{

    [Fact]
    public void InterpolationSettingsRejectInvalidValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new InterpolationSettings(0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new InterpolationSettings(1, 1));
    }

    [Fact]
    public void TrySampleInterpolatesPositionRotationAndScaleAtMidpoint()
    {
        var buffer = new RemoteTransformBuffer(4);
        buffer.AddSample(1, 10, Vector3.Zero, Vector3.Zero, Vector3.One);
        buffer.AddSample(
            1,
            20,
            new Vector3(10.0, 4.0, 2.0),
            new Vector3(10.0, 20.0, 30.0),
            new Vector3(3.0, 5.0, 7.0));

        var sampled = buffer.TrySample(
            1,
            15.0,
            out var position,
            out var rotationDegrees,
            out var scale);

        Assert.True(sampled);
        Assert.Equal(5.0, position.X, precision: 5);
        Assert.Equal(2.0, position.Y, precision: 5);
        Assert.Equal(5.0, rotationDegrees.X, precision: 5);
        Assert.Equal(2.0, scale.X, precision: 5);
        Assert.Equal(4.0, scale.Z, precision: 5);
    }

    [Fact]
    public void TrySampleUsesFirstSampleBeforeFirstTick()
    {
        var buffer = new RemoteTransformBuffer(4);
        buffer.AddSample(1, 10, new Vector3(2.0, 0.0, 0.0), Vector3.Zero, Vector3.One);
        buffer.AddSample(1, 20, new Vector3(8.0, 0.0, 0.0), Vector3.Zero, Vector3.One);

        buffer.TrySample(1, 5.0, out var position, out _, out _);

        Assert.Equal(2.0, position.X, precision: 5);
    }

    [Fact]
    public void TrySampleHoldsLastSampleAfterLastTick()
    {
        var buffer = new RemoteTransformBuffer(4);
        buffer.AddSample(1, 10, new Vector3(2.0, 0.0, 0.0), Vector3.Zero, Vector3.One);
        buffer.AddSample(1, 20, new Vector3(8.0, 0.0, 0.0), Vector3.Zero, Vector3.One);

        buffer.TrySample(1, 25.0, out var position, out _, out _);

        Assert.Equal(8.0, position.X, precision: 5);
    }

    [Fact]
    public void AddSampleCapDropsOldestSamples()
    {
        var buffer = new RemoteTransformBuffer(3);
        buffer.AddSample(1, 1, new Vector3(1.0, 0.0, 0.0), Vector3.Zero, Vector3.One);
        buffer.AddSample(1, 2, new Vector3(2.0, 0.0, 0.0), Vector3.Zero, Vector3.One);
        buffer.AddSample(1, 3, new Vector3(3.0, 0.0, 0.0), Vector3.Zero, Vector3.One);
        buffer.AddSample(1, 4, new Vector3(4.0, 0.0, 0.0), Vector3.Zero, Vector3.One);

        buffer.TrySample(1, 1.0, out var position, out _, out _);

        Assert.Equal(2.0, position.X, precision: 5);
    }

    [Fact]
    public void TrySampleInterpolatesRotationAcrossZeroDegrees()
    {
        var buffer = new RemoteTransformBuffer(4);
        buffer.AddSample(1, 0, Vector3.Zero, new Vector3(350.0, 0.0, 0.0), Vector3.One);
        buffer.AddSample(1, 10, Vector3.Zero, new Vector3(10.0, 0.0, 0.0), Vector3.One);

        buffer.TrySample(1, 5.0, out _, out var rotationDegrees, out _);

        var wrappedAngle = rotationDegrees.X % 360.0;
        Assert.Equal(0.0, wrappedAngle, precision: 5);
    }

    [Fact]
    public void OutOfOrderSamplesRemainSortedForSampling()
    {
        var buffer = new RemoteTransformBuffer(4);
        buffer.AddSample(1, 20, new Vector3(20.0, 0.0, 0.0), Vector3.Zero, Vector3.One);
        buffer.AddSample(1, 10, new Vector3(10.0, 0.0, 0.0), Vector3.Zero, Vector3.One);

        buffer.TrySample(1, 15.0, out var position, out _, out _);

        Assert.Equal(15.0, position.X, precision: 5);
    }
}
