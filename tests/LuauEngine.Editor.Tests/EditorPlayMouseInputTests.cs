using System.Numerics;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Runtime;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class EditorPlayMouseInputTests
{
    private const double FrameSeconds = 1.0 / 60.0;

    [Fact]
    public void MouseCallsReachThePlayInputWhilePlaying()
    {
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog());
        viewModel.TogglePlayCommand.Execute(null);
        Assert.True(viewModel.IsPlaying);
        InputState input = viewModel.PlayInput!;

        viewModel.PlayMouseMove(new Vector2(10f, 20f));
        viewModel.PlayMouseMove(new Vector2(14f, 23f));
        viewModel.PlayMouseButton(MouseButton.Left, isDown: true);
        viewModel.PlayMouseWheel(-1.5);

        Assert.Equal(new Vector2(14f, 23f), input.MousePosition);
        Assert.Equal(new Vector2(4f, 3f), input.MouseDelta);
        Assert.True(input.IsDown(MouseButton.Left));
        Assert.True(input.WasPressed(MouseButton.Left));
        Assert.Equal(-1.5, input.WheelDelta);

        viewModel.AdvancePlay(FrameSeconds);
        viewModel.PlayMouseButton(MouseButton.Left, isDown: false);
        Assert.False(input.IsDown(MouseButton.Left));
        Assert.True(input.WasReleased(MouseButton.Left));
        viewModel.TogglePlayCommand.Execute(null);
    }

    [Fact]
    public void ViewportSizeIsKeptForTheNextPlaySession()
    {
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog());
        viewModel.SetPlayViewportSize(new Vector2(640f, 360f));

        viewModel.TogglePlayCommand.Execute(null);
        Assert.Equal(new Vector2(640f, 360f), viewModel.PlayInput!.ScreenSize);

        viewModel.SetPlayViewportSize(new Vector2(800f, 450f));
        Assert.Equal(new Vector2(800f, 450f), viewModel.PlayInput.ScreenSize);
        viewModel.TogglePlayCommand.Execute(null);
    }

    [Fact]
    public void CaptureLossReleasesOnlyMouseButtonsAndFocusLossReleasesEverything()
    {
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog());
        viewModel.TogglePlayCommand.Execute(null);
        InputState input = viewModel.PlayInput!;
        viewModel.PlayKeyDown(Key.W);
        viewModel.PlayMouseButton(MouseButton.Right, isDown: true);

        viewModel.ReleasePlayMouseButtons();
        Assert.False(input.IsDown(MouseButton.Right));
        Assert.True(input.IsDown(Key.W));

        viewModel.PlayMouseButton(MouseButton.Middle, isDown: true);
        viewModel.ReleasePlayInput();
        Assert.False(input.IsDown(MouseButton.Middle));
        Assert.False(input.IsDown(Key.W));
        viewModel.TogglePlayCommand.Execute(null);
    }

    [Fact]
    public void MouseCallsAreNoopsOutsidePlayMode()
    {
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog());

        viewModel.PlayMouseMove(new Vector2(1f, 2f));
        viewModel.PlayMouseButton(MouseButton.Left, isDown: true);
        viewModel.PlayMouseWheel(1.0);
        viewModel.SetPlayViewportSize(new Vector2(100f, 100f));
        viewModel.ReleasePlayMouseButtons();

        Assert.Null(viewModel.PlayInput);
    }
}
