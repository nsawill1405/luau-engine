using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class AudioComponentValidationTests
{
    [Theory]
    [InlineData(-0.1)]
    [InlineData(4.1)]
    [InlineData(double.NaN)]
    public void RejectsVolumeOutsideRange(double volume)
    {
        string message = ValidationMessage(new AudioSourceComponent { Volume = volume });

        Assert.Contains("between 0 and 4", message);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(4.1)]
    [InlineData(double.PositiveInfinity)]
    public void RejectsPitchOutsideRange(double pitch)
    {
        string message = ValidationMessage(new AudioSourceComponent { Pitch = pitch });

        Assert.Contains("greater than 0 and at most 4", message);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-2.0)]
    [InlineData(double.NaN)]
    public void RejectsBadMinimumDistance(double distance)
    {
        string message = ValidationMessage(new AudioSourceComponent { MinDistance = distance });

        Assert.Contains("minimum distance", message);
    }

    [Fact]
    public void RejectsMaximumDistanceBelowMinimumOrNotFinite()
    {
        string belowMinimum = ValidationMessage(
            new AudioSourceComponent { MinDistance = 5.0, MaxDistance = 4.0 });
        string infinite = ValidationMessage(
            new AudioSourceComponent { MaxDistance = double.PositiveInfinity });

        Assert.Contains("maximum distance", belowMinimum);
        Assert.Contains("maximum distance", infinite);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(256)]
    public void RejectsPriorityOutsideRange(int priority)
    {
        string message = ValidationMessage(new AudioSourceComponent { Priority = priority });

        Assert.Contains("between 0 and 255", message);
    }

    [Fact]
    public void RejectsTwoAudioListenersInOneScene()
    {
        SceneDocument scene = new();
        scene.CreateObject("First").AddComponent(new AudioListenerComponent());
        scene.CreateObject("Second").AddComponent(new AudioListenerComponent());

        SceneSerializationException exception = Assert.Throws<SceneSerializationException>(
            () => SceneValidator.Validate(scene));

        Assert.Contains("at most one audio listener", exception.Message);
    }

    [Fact]
    public void AllowsOneListenerAndBoundaryValues()
    {
        SceneDocument scene = new();
        scene.CreateObject("Listener").AddComponent(new AudioListenerComponent());
        scene.CreateObject("Sound").AddComponent(new AudioSourceComponent
        {
            Volume = 4.0,
            Pitch = 4.0,
            MinDistance = 2.0,
            MaxDistance = 2.0,
            Priority = 255
        });

        SceneValidator.Validate(scene);
    }

    private static string ValidationMessage(AudioSourceComponent source)
    {
        SceneDocument scene = new();
        scene.CreateObject("Sound").AddComponent(source);
        SceneSerializationException exception = Assert.Throws<SceneSerializationException>(
            () => SceneValidator.Validate(scene));
        return exception.Message;
    }
}
