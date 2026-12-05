using LuauEngine.Audio;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class OpenAlSpaceTests
{
    [Fact]
    public void IdentityListenerForwardMirrorsToOpenAlForward()
    {
        Vector3 worldForward = new(0.0, 0.0, 1.0);

        Vector3 openAlForward = OpenAlSpace.ToOpenAl(worldForward);

        Assert.Equal(0.0, openAlForward.X);
        Assert.Equal(0.0, openAlForward.Y);
        Assert.True(openAlForward.Z < 0.0);
    }

    [Fact]
    public void PositiveWorldXStaysOnOpenALsRight()
    {
        Vector3 rightOfIdentityListener = new(1.0, 0.0, 0.0);

        Vector3 openAlPosition = OpenAlSpace.ToOpenAl(rightOfIdentityListener);

        Assert.True(openAlPosition.X > 0.0);
        Assert.Equal(0.0, openAlPosition.Y);
        Assert.Equal(0.0, openAlPosition.Z);
    }

    [Fact]
    public void PositiveWorldZIsInFrontOfOpenALsIdentityListener()
    {
        Vector3 inFrontOfIdentityListener = new(0.0, 0.0, 1.0);

        Vector3 openAlPosition = OpenAlSpace.ToOpenAl(inFrontOfIdentityListener);

        Assert.Equal(0.0, openAlPosition.X);
        Assert.Equal(0.0, openAlPosition.Y);
        Assert.True(openAlPosition.Z < 0.0);
    }

    [Fact]
    public void ArbitraryPositionsAndDirectionsMirrorOnlyZ()
    {
        Vector3 worldVector = new(2.0, 3.0, 4.0);

        Vector3 openAlVector = OpenAlSpace.ToOpenAl(worldVector);

        Assert.Equal(new Vector3(2.0, 3.0, -4.0), openAlVector);
    }
}
