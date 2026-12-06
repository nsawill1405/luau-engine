using System.Numerics;
using LuauEngine.Runtime;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class InputStateTests
{
    [Fact]
    public void PressedLastsOneFrameWhileDownStays()
    {
        InputState input = new();
        input.KeyDown(Key.Space);

        input.BeginFrame();
        Assert.True(input.IsDown(Key.Space));
        Assert.True(input.WasPressed(Key.Space));
        input.EndFrame();

        input.BeginFrame();
        Assert.True(input.IsDown(Key.Space));
        Assert.False(input.WasPressed(Key.Space));
        input.EndFrame();
    }

    [Fact]
    public void ReleaseReportsForOneFrame()
    {
        InputState input = new();
        input.KeyDown(Key.A);
        input.BeginFrame();
        input.EndFrame();

        input.KeyUp(Key.A);
        input.BeginFrame();
        Assert.False(input.IsDown(Key.A));
        Assert.True(input.WasReleased(Key.A));
        input.EndFrame();

        input.BeginFrame();
        Assert.False(input.WasReleased(Key.A));
        input.EndFrame();
    }

    [Fact]
    public void TapWithinOneFrameReportsBothEdges()
    {
        InputState input = new();
        input.KeyDown(Key.E);
        input.KeyUp(Key.E);

        input.BeginFrame();

        Assert.False(input.IsDown(Key.E));
        Assert.True(input.WasPressed(Key.E));
        Assert.True(input.WasReleased(Key.E));
    }

    [Fact]
    public void RepeatedKeyDownDoesNotPressAgain()
    {
        InputState input = new();
        input.KeyDown(Key.W);
        input.BeginFrame();
        input.EndFrame();

        input.KeyDown(Key.W);
        input.BeginFrame();

        Assert.True(input.IsDown(Key.W));
        Assert.False(input.WasPressed(Key.W));
    }

    [Fact]
    public void FixedStepLatchSurvivesFramesWithoutAFixedStep()
    {
        InputState input = new();
        input.KeyDown(Key.Space);
        input.KeyUp(Key.Space);
        input.BeginFrame();
        input.EndFrame();

        input.BeginFrame();
        Assert.False(input.WasPressed(Key.Space));
        Assert.True(input.WasPressedSinceLastFixedStep(Key.Space));
        Assert.True(input.WasReleasedSinceLastFixedStep(Key.Space));
        input.EndFixedStep();

        Assert.False(input.WasPressedSinceLastFixedStep(Key.Space));
        Assert.False(input.WasReleasedSinceLastFixedStep(Key.Space));
        input.EndFrame();
    }

    [Fact]
    public void ReleaseAllReleasesHeldKeysAndButtons()
    {
        InputState input = new();
        input.KeyDown(Key.LeftShift);
        input.MouseButtonDown(MouseButton.Right);
        input.BeginFrame();
        input.EndFrame();

        input.ReleaseAll();
        input.BeginFrame();

        Assert.False(input.IsDown(Key.LeftShift));
        Assert.False(input.IsDown(MouseButton.Right));
        Assert.True(input.WasReleased(Key.LeftShift));
        Assert.True(input.WasReleased(MouseButton.Right));
    }

    [Fact]
    public void MouseDeltaAndWheelAccumulateAndClearAtEndFrame()
    {
        InputState input = new();
        input.MouseMove(new Vector2(10f, 10f));
        input.MouseMove(new Vector2(13f, 8f));
        input.MouseMove(new Vector2(15f, 9f));
        input.MouseWheel(1.0);
        input.MouseWheel(0.5);
        input.MouseWheel2D(0.25, 0.0);

        input.BeginFrame();
        Assert.Equal(new Vector2(15f, 9f), input.MousePosition);
        Assert.Equal(new Vector2(5f, -1f), input.MouseDelta);
        Assert.Equal(1.5, input.WheelDelta);
        Assert.Equal(0.25, input.WheelDeltaX);
        input.EndFrame();

        Assert.Equal(Vector2.Zero, input.MouseDelta);
        Assert.Equal(0.0, input.WheelDelta);
        Assert.Equal(0.0, input.WheelDeltaX);
        Assert.Equal(new Vector2(15f, 9f), input.MousePosition);
    }

    [Fact]
    public void MouseButtonsHaveTheSameEdges()
    {
        InputState input = new();
        input.MouseButtonDown(MouseButton.Left);

        input.BeginFrame();

        Assert.True(input.IsDown(MouseButton.Left));
        Assert.True(input.WasPressed(MouseButton.Left));
        Assert.True(input.WasPressedSinceLastFixedStep(MouseButton.Left));
        Assert.False(input.IsDown(MouseButton.Middle));
    }

    [Fact]
    public void UnknownKeyIsIgnoredAndUndefinedKeyThrows()
    {
        InputState input = new();

        input.KeyDown(Key.Unknown);

        Assert.False(input.IsDown(Key.Unknown));
        Assert.Throws<ArgumentOutOfRangeException>(() => input.KeyDown((Key)9999));
    }

    [Fact]
    public void ScreenSizeIsStoredAndRejectsBadValues()
    {
        InputState input = new();
        Assert.Equal(Vector2.Zero, input.ScreenSize);

        input.SetScreenSize(new Vector2(1280f, 720f));

        Assert.Equal(new Vector2(1280f, 720f), input.ScreenSize);
        Assert.Throws<ArgumentOutOfRangeException>(() => input.SetScreenSize(new Vector2(-1f, 10f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => input.SetScreenSize(new Vector2(float.NaN, 10f)));
    }

    [Fact]
    public void ReleaseMouseButtonsKeepsKeysHeld()
    {
        InputState input = new();
        input.KeyDown(Key.W);
        input.MouseButtonDown(MouseButton.Left);

        input.ReleaseMouseButtons();

        Assert.True(input.IsDown(Key.W));
        Assert.False(input.IsDown(MouseButton.Left));
        Assert.True(input.WasReleased(MouseButton.Left));
    }

    [Fact]
    public void FrameCallsMustPair()
    {
        InputState input = new();

        Assert.Throws<InvalidOperationException>(() => input.EndFrame());
        input.BeginFrame();
        Assert.Throws<InvalidOperationException>(() => input.BeginFrame());
    }
}
