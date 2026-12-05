using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using LuauEngine.Scene;
using Xunit;
using AvaloniaMouseButton = Avalonia.Input.MouseButton;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class ViewportQolTests
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 800;

    [Fact]
    public void LiveExplorerSearchFiltersHierarchyAndKeepsAncestorsVisible()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.SelectedNode = viewModel.RootNodes[0];
        viewModel.AddNodeCommand.Execute("Empty");
        SceneNode folder = viewModel.SelectedNode!;
        folder.Name = "Props";
        viewModel.AddNodeCommand.Execute("Mesh");
        SceneNode nested = viewModel.SelectedNode!;
        nested.Name = "GoldenCoin";

        viewModel.HierarchyFilter = "Golden";
        Assert.True(viewModel.HasHierarchyFilter);
        Assert.True(viewModel.RootNodes[0].IsFilterVisible);
        Assert.True(folder.IsFilterVisible);
        Assert.True(nested.IsFilterVisible);

        SceneNode camera = viewModel.RootNodes[0].Children.First(node => node.Name == "Main Camera");
        Assert.False(camera.IsFilterVisible);

        // also matches by component name
        viewModel.HierarchyFilter = "Camera";
        Assert.True(camera.IsFilterVisible);
        Assert.False(folder.IsFilterVisible);

        viewModel.ClearHierarchyFilterCommand.Execute(null);
        Assert.False(viewModel.HasHierarchyFilter);
        Assert.True(folder.IsFilterVisible);
        Assert.True(nested.IsFilterVisible);
        Assert.True(camera.IsFilterVisible);
    }

    [AvaloniaFact]
    public void WorldSpaceToggleSwitchesGizmoAxesOnRotatedObject()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        ViewportPanel viewport = window.GetVisualDescendants().OfType<ViewportPanel>().Single();

        SceneNode target = viewModel.RootNodes[0].Children[3];
        target.Transform.RotationY = 90.0;
        viewModel.SelectedNode = target;
        viewModel.SetToolCommand.Execute("Move");
        Dispatcher.UIThread.RunJobs();

        Point localEndX = viewport.GetGizmoAxisScreenEnd(0)!.Value;
        Assert.False(viewModel.UseWorldSpace);
        Assert.Equal("Local space", viewModel.GizmoSpaceText);

        viewModel.ToggleGizmoSpaceCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.UseWorldSpace);
        Assert.Equal("World space", viewModel.GizmoSpaceText);
        Point worldEndX = viewport.GetGizmoAxisScreenEnd(0)!.Value;
        double shift = Math.Abs(worldEndX.X - localEndX.X) + Math.Abs(worldEndX.Y - localEndX.Y);
        Assert.True(shift > 20.0, "Switching a 90-degree rotated object to World space must reorient the +X axis.");

        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void MarqueeBoxSelectSelectsEnclosedObjectsInViewport()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        ViewportPanel viewport = window.GetVisualDescendants().OfType<ViewportPanel>().Single();
        viewModel.SetToolCommand.Execute("Select");
        viewModel.SelectedNode = viewModel.RootNodes[0];
        Dispatcher.UIThread.RunJobs();

        // start below the top-left viewport camera/overlay pill
        Point topLeft = viewport.TranslatePoint(new Point(20.0, 60.0), window)!.Value;
        Point bottomRight = viewport.TranslatePoint(
            new Point(viewport.Bounds.Width - 20.0, viewport.Bounds.Height - 20.0),
            window)!.Value;

        window.MouseDown(topLeft, AvaloniaMouseButton.Left, RawInputModifiers.None);
        window.MouseMove(bottomRight, RawInputModifiers.LeftMouseButton);
        Assert.Equal(ViewportDragMode.MarqueeSelect, viewport.DragMode);
        window.MouseUp(bottomRight, AvaloniaMouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(ViewportDragMode.None, viewport.DragMode);
        Assert.True(
            viewModel.AllSelectedNodes().Count() >= 2,
            "Marquee across viewport should select multiple objects.");
        window.Close();
    }

    [AvaloniaFact]
    public void SceneGizmosDrawCollidersAndCameraFrustumsAndToggleCleanly()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode player = viewModel.RootNodes[0].Children[3];
        player.AddComponent(new BoxColliderComponent());
        viewModel.SelectedNode = player;

        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        ViewportPanel viewport = window.GetVisualDescendants().OfType<ViewportPanel>().Single();
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.ShowSceneGizmos);
        Assert.True(
            viewport.VisibleSceneGizmoLineCount >= 20,
            "Camera frustum and box collider should render gizmo lines.");

        string outputDir = Path.Combine(FindRepositoryRoot(), "artifacts", "ui-verify");
        Directory.CreateDirectory(outputDir);
        CaptureWindow(window, Path.Combine(outputDir, "viewport-qol-gizmos.png"));

        viewModel.ToggleSceneGizmosCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.False(viewModel.ShowSceneGizmos);
        Assert.Equal(0, viewport.VisibleSceneGizmoLineCount);

        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    private static void CaptureWindow(MainWindow window, string outputPath)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(outputPath);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "LuauEngine.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find LuauEngine.sln.");
    }
}
