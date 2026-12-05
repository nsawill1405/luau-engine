using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class ViewportCameraUiTests
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 800;
    private const int PlayerIndex = 3;
    private const double DragPixels = 100.0;

    [AvaloniaFact]
    public void RightDragOrbitsTheEditorCamera()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        Point start = ViewportCentre(window);
        Point end = new(start.X + DragPixels, start.Y);

        window.MouseDown(start, MouseButton.Right, RawInputModifiers.None);
        window.MouseMove(end, RawInputModifiers.RightMouseButton);
        window.MouseUp(end, MouseButton.Right, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        double expectedYaw = DragPixels * ViewportPanel.OrbitDegreesPerPixel;
        Assert.Equal(expectedYaw, viewModel.EditorCamera.YawDegrees, 3);
        Assert.Equal(EditorCamera.DefaultPitchDegrees, viewModel.EditorCamera.PitchDegrees, 3);
        Assert.Equal(ViewportDragMode.None, FindViewport(window).DragMode);
        Assert.False(viewModel.IsDirty);
        window.Close();
    }

    [AvaloniaFact]
    public void AltLeftDragOrbitsAndShiftRightDragPans()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        Point start = ViewportCentre(window);
        Point below = new(start.X, start.Y + DragPixels);

        window.MouseDown(start, MouseButton.Left, RawInputModifiers.Alt);
        window.MouseMove(below, RawInputModifiers.Alt | RawInputModifiers.LeftMouseButton);
        window.MouseUp(below, MouseButton.Left, RawInputModifiers.Alt);
        double expectedPitch = EditorCamera.DefaultPitchDegrees + (DragPixels * ViewportPanel.OrbitDegreesPerPixel);
        Assert.Equal(expectedPitch, viewModel.EditorCamera.PitchDegrees, 3);

        viewModel.ResetEditorCameraCommand.Execute(null);
        Point left = new(start.X - DragPixels, start.Y);
        window.MouseDown(start, MouseButton.Right, RawInputModifiers.Shift);
        window.MouseMove(left, RawInputModifiers.Shift | RawInputModifiers.RightMouseButton);
        window.MouseUp(left, MouseButton.Right, RawInputModifiers.Shift);
        Dispatcher.UIThread.RunJobs();

        // dragging the scene left slides the target to the right
        Assert.True(viewModel.EditorCamera.Target.X > 0f, "Target x was " + viewModel.EditorCamera.Target.X + ".");
        Assert.Equal(EditorCamera.DefaultYawDegrees, viewModel.EditorCamera.YawDegrees, 3);
        window.Close();
    }

    [AvaloniaFact]
    public void MiddleDragPans()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        Point start = ViewportCentre(window);
        Point right = new(start.X + DragPixels, start.Y);

        window.MouseDown(start, MouseButton.Middle, RawInputModifiers.None);
        window.MouseMove(right, RawInputModifiers.MiddleMouseButton);
        window.MouseUp(right, MouseButton.Middle, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.EditorCamera.Target.X < 0f, "Target x was " + viewModel.EditorCamera.Target.X + ".");
        window.Close();
    }

    [AvaloniaFact]
    public void WheelZoomsTheEditorCamera()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        int initialViewVersion = viewModel.ViewVersion;

        window.MouseWheel(ViewportCentre(window), new Avalonia.Vector(0, 1), RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        double expectedDistance = EditorCamera.DefaultDistance * EditorCamera.ZoomScalePerStep;
        Assert.Equal(expectedDistance, viewModel.EditorCamera.Distance, 4);
        Assert.True(viewModel.ViewVersion > initialViewVersion);
        window.Close();
    }

    [AvaloniaFact]
    public void FKeyWithViewportFocusFramesTheSelection()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        Point centre = ViewportCentre(window);
        window.MouseDown(centre, MouseButton.Left, RawInputModifiers.None);
        window.MouseUp(centre, MouseButton.Left, RawInputModifiers.None);
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[PlayerIndex];
        Dispatcher.UIThread.RunJobs();
        Assert.True(FindViewport(window).IsFocused);

        HeadlessKeyboard.Press(window, new KeyGesture(Key.F), PhysicalKey.F);

        Assert.Equal(new Vector3(0f, 1f, 0f), viewModel.EditorCamera.Target);
        window.Close();
    }

    [AvaloniaFact]
    public void FKeyInATextBoxLeavesTheCameraAlone()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[PlayerIndex];
        Dispatcher.UIThread.RunJobs();
        InspectorPanel inspector = window.GetVisualDescendants().OfType<InspectorPanel>().Single();
        TextBox nameBox = inspector.GetVisualDescendants().OfType<TextBox>().First();
        Assert.True(nameBox.Focus());
        int initialViewVersion = viewModel.ViewVersion;

        HeadlessKeyboard.Press(window, new KeyGesture(Key.F), PhysicalKey.F);

        Assert.Equal(Vector3.Zero, viewModel.EditorCamera.Target);
        Assert.Equal(EditorCamera.DefaultDistance, viewModel.EditorCamera.Distance, 6);
        Assert.Equal(initialViewVersion, viewModel.ViewVersion);
        window.Close();
    }

    [AvaloniaFact]
    public void SceneCameraButtonTogglesTheViewingCamera()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        Button button = FindViewport(window).GetVisualDescendants()
            .OfType<Button>()
            .Single(candidate => candidate.Name == "SceneCameraButton");
        Assert.DoesNotContain("toolActive", button.Classes);

        button.Command!.Execute(button.CommandParameter);
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.UseSceneCamera);
        Assert.Contains("toolActive", button.Classes);
        window.Close();
    }

    private static ViewportPanel FindViewport(MainWindow window)
    {
        return window.GetVisualDescendants().OfType<ViewportPanel>().Single();
    }

    private static Point ViewportCentre(MainWindow window)
    {
        ViewportPanel viewport = FindViewport(window);
        Point localCentre = new(viewport.Bounds.Width * 0.5, viewport.Bounds.Height * 0.5);
        Point? windowPoint = viewport.TranslatePoint(localCentre, window);
        Assert.NotNull(windowPoint);
        return windowPoint.Value;
    }
}
