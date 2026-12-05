using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class OwnerStateValidatorTests
{
    private readonly OwnerStateValidator validator = new(1.0 / 60.0);

    [Fact]
    public void NonFiniteStatesAreRejected()
    {
        Assert.False(OwnerStateValidator.IsFinite(new Vector3(double.NaN, 0.0, 0.0)));
        Assert.False(OwnerStateValidator.IsFinite(new Vector3(0.0, double.PositiveInfinity, 0.0)));
        Assert.True(OwnerStateValidator.IsFinite(new Vector3(1.0, 2.0, 3.0)));
    }

    [Fact]
    public void TravelWithinSpeedPlusSlackIsNotClamped()
    {
        // one host step at speed 20 allows 20/60 + 0.5 = 0.833 metres
        Vector3? clamped = validator.ClampPosition(Vector3.Zero, new Vector3(0.8, 0.0, 0.0), 0.833);
        Assert.Null(clamped);
    }

    [Fact]
    public void OverFastTravelIsClampedAlongTheMovementDirection()
    {
        Vector3? clamped = validator.ClampPosition(Vector3.Zero, new Vector3(30.0, 0.0, 40.0), 5.0);
        Assert.NotNull(clamped);
        Assert.Equal(3.0, clamped!.Value.X, 3);
        Assert.Equal(4.0, clamped.Value.Z, 3);
    }

    [Fact]
    public void AllowedTravelScalesWithElapsedHostSteps()
    {
        double oneStep = validator.AllowedTravel(20.0, 1);
        double tenSteps = validator.AllowedTravel(20.0, 10);
        Assert.Equal(20.0 / 60.0 + 0.5, oneStep, 6);
        Assert.Equal((20.0 * 10.0 / 60.0) + 0.5, tenSteps, 6);
    }

    [Fact]
    public void ZeroElapsedStepsStillGrantsOneStepOfTravel()
    {
        Assert.Equal(validator.AllowedTravel(20.0, 1), validator.AllowedTravel(20.0, 0), 9);
    }
}
