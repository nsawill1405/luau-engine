using System.Numerics;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class EditorCameraViewModelTests
{
    private const int PlayerIndex = 3;

    [Fact]
    public void CameraMovesAdvanceViewVersionWithoutTouchingTheScene()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        int initialSceneVersion = viewModel.SceneVersion;
        int initialViewVersion = viewModel.ViewVersion;

        viewModel.EditorCamera.Orbit(20.0, 5.0);
        viewModel.EditorCamera.Pan(0.1, 0.1);
        viewModel.EditorCamera.Zoom(2.0);
        viewModel.FrameSelectionCommand.Execute(null);
        viewModel.ResetEditorCameraCommand.Execute(null);

        Assert.Equal(initialViewVersion + 5, viewModel.ViewVersion);
        Assert.Equal(initialSceneVersion, viewModel.SceneVersion);
        Assert.False(viewModel.IsDirty);
        Assert.False(viewModel.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void ToggleSceneCameraFlipsTheFlagAndAdvancesViewVersion()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        int initialViewVersion = viewModel.ViewVersion;
        Assert.False(viewModel.UseSceneCamera);

        viewModel.ToggleSceneCameraCommand.Execute(null);
        Assert.True(viewModel.UseSceneCamera);
        viewModel.UseSceneCamera = false;

        Assert.Equal(initialViewVersion + 2, viewModel.ViewVersion);
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void FrameSelectionTargetsTheSelectedObject()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode player = viewModel.RootNodes[0].Children[PlayerIndex];
        viewModel.SelectedNode = player;

        viewModel.FrameSelectionCommand.Execute(null);

        EditorCamera camera = viewModel.EditorCamera;
        double expectedDistance = SceneFraming.DefaultRadius / Math.Sin(Math.PI / 6.0);
        Assert.Equal(new Vector3(0f, 1f, 0f), camera.Target);
        Assert.Equal(expectedDistance, camera.Distance, 4);
    }

    [Fact]
    public void FrameSelectionUsesTheObjectScaleAndParent()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode player = viewModel.RootNodes[0].Children[PlayerIndex];
        viewModel.SelectedNode = player;
        player.Transform.PositionX = 2.0;
        viewModel.AddNodeCommand.Execute("Mesh");
        SceneNode child = viewModel.SelectedNode!;
        child.Transform.PositionZ = 3.0;
        child.Transform.ScaleY = 4.0;

        viewModel.FrameSelectionCommand.Execute(null);

        EditorCamera camera = viewModel.EditorCamera;
        double expectedRadius = 4.0 * Math.Sqrt(3.0) * 0.5;
        double expectedDistance = expectedRadius / Math.Sin(Math.PI / 6.0);
        Assert.Equal(2f, camera.Target.X, 4);
        Assert.Equal(1f, camera.Target.Y, 4);
        Assert.Equal(3f, camera.Target.Z, 4);
        Assert.Equal(expectedDistance, camera.Distance, 4);
    }

    [Fact]
    public void FrameSelectionWithTheRootFramesTheWholeScene()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.SelectedNode = viewModel.RootNodes[0];

        viewModel.FrameSelectionCommand.Execute(null);

        FramingSphere expected = SceneFraming.ForScene(viewModel.Document);
        EditorCamera camera = viewModel.EditorCamera;
        Assert.Equal(expected.Center, camera.Target);
        Assert.Equal(expected.Radius / Math.Sin(Math.PI / 6.0), camera.Distance, 4);

        // the 12 unit ground dominates, so the sphere has to cover its corners
        Assert.True(expected.Radius >= 6.0 * Math.Sqrt(2.0), "Radius was " + expected.Radius + ".");
    }

    [Fact]
    public void FrameSelectionWithNothingSelectedFramesTheWholeScene()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.SelectedNode = null;

        viewModel.FrameSelectionCommand.Execute(null);

        FramingSphere expected = SceneFraming.ForScene(viewModel.Document);
        Assert.Equal(expected.Center, viewModel.EditorCamera.Target);
    }
}
