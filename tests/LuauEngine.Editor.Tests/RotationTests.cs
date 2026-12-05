using LuauEngine.Scene;
using Xunit;
using NumericsQuaternion = System.Numerics.Quaternion;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Tests;

public sealed class RotationTests
{
    private const double AngleToleranceDegrees = 0.01;
    private const float QuaternionTolerance = 0.0001f;

    [Theory]
    [InlineData(0.0, 0.0, 0.0)]
    [InlineData(30.0, 0.0, 0.0)]
    [InlineData(0.0, 45.0, 0.0)]
    [InlineData(0.0, 0.0, -60.0)]
    [InlineData(10.0, 20.0, 30.0)]
    [InlineData(-45.0, 170.0, -120.0)]
    [InlineData(89.0, 35.0, -15.0)]
    [InlineData(-89.0, -120.0, 75.0)]
    public void EulerAnglesRoundTrip(double pitch, double yaw, double roll)
    {
        Vector3 degrees = new(pitch, yaw, roll);

        Vector3 roundTripped = Rotation.ToEulerDegrees(Rotation.FromEulerDegrees(degrees));

        Assert.InRange(roundTripped.X, pitch - AngleToleranceDegrees, pitch + AngleToleranceDegrees);
        Assert.InRange(roundTripped.Y, yaw - AngleToleranceDegrees, yaw + AngleToleranceDegrees);
        Assert.InRange(roundTripped.Z, roll - AngleToleranceDegrees, roll + AngleToleranceDegrees);
    }

    [Theory]
    [InlineData(90.0, 40.0, 10.0)]
    [InlineData(-90.0, -30.0, 60.0)]
    public void GimbalLockAnglesRebuildTheSameRotation(double pitch, double yaw, double roll)
    {
        NumericsQuaternion original = Rotation.FromEulerDegrees(new Vector3(pitch, yaw, roll));

        Vector3 degrees = Rotation.ToEulerDegrees(original);
        NumericsQuaternion rebuilt = Rotation.FromEulerDegrees(degrees);

        float alignment = MathF.Abs(NumericsQuaternion.Dot(original, rebuilt));
        Assert.InRange(alignment, 1.0f - QuaternionTolerance, 1.0f + QuaternionTolerance);
    }

    [Fact]
    public void AppliesRollThenPitchThenYaw()
    {
        NumericsQuaternion rotation = Rotation.FromEulerDegrees(new Vector3(90.0, 90.0, 90.0));
        NumericsQuaternion roll = NumericsQuaternion.CreateFromAxisAngle(NumericsVector3.UnitZ, MathF.PI / 2.0f);
        NumericsQuaternion pitch = NumericsQuaternion.CreateFromAxisAngle(NumericsVector3.UnitX, MathF.PI / 2.0f);
        NumericsQuaternion yaw = NumericsQuaternion.CreateFromAxisAngle(NumericsVector3.UnitY, MathF.PI / 2.0f);

        NumericsVector3 expected = NumericsVector3.Transform(
            NumericsVector3.Transform(NumericsVector3.Transform(NumericsVector3.UnitX, roll), pitch),
            yaw);
        NumericsVector3 actual = NumericsVector3.Transform(NumericsVector3.UnitX, rotation);

        Assert.InRange(NumericsVector3.Distance(expected, actual), 0.0f, QuaternionTolerance);
    }
}
