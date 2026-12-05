using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using InputState = LuauEngine.Runtime.InputState;
using Xunit;
using AvaloniaMouseButton = Avalonia.Input.MouseButton;
using EngineMouseButton = LuauEngine.Runtime.MouseButton;
using NumericsVector2 = System.Numerics.Vector2;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class ViewportPlayInputUiTests
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 800;
    private const double MovePixels = 40.0;

    [AvaloniaFact]
    public void PointerEventsReachThePlayInputInsteadOfTheCamera()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        ViewportPanel viewport = FindViewport(window);
        viewModel.TogglePlayCommand.Execute(null);
        InputState input = viewModel.PlayInput!;
        Point localStart = new(100.0, 80.0);
        Point localEnd = new(localStart.X + MovePixels, localStart.Y);

        window.MouseDown(ToWindow(viewport, window, localStart), AvaloniaMouseButton.Right, RawInputModifiers.None);
        window.MouseMove(ToWindow(viewport, window, localEnd), RawInputModifiers.RightMouseButton);
        Dispatcher.UIThread.RunJobs();

        // headless render scaling is 1, so viewport pixels equal local coordinates
        Assert.True(input.IsDown(EngineMouseButton.Right));
        Assert.Equal(new NumericsVector2(140f, 80f), input.MousePosition);
        Assert.Equal(new NumericsVector2((float)MovePixels, 0f), input.MouseDelta);
        Assert.Equal(EditorCamera.DefaultYawDegrees, viewModel.EditorCamera.YawDegrees, 3);

        window.MouseUp(ToWindow(viewport, window, localEnd), AvaloniaMouseButton.Right, RawInputModifiers.None);
        window.MouseWheel(ToWindow(viewport, window, localEnd), new Vector(0, 2), RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.False(input.IsDown(EngineMouseButton.Right));
        Assert.Equal(2.0, input.WheelDelta);
        Assert.Equal(EditorCamera.DefaultDistance, viewModel.EditorCamera.Distance, 4);
        NumericsVector2 expectedSize = new((float)viewport.Bounds.Width, (float)viewport.Bounds.Height);
        Assert.Equal(expectedSize, input.ScreenSize);

        viewModel.TogglePlayCommand.Execute(null);
        window.Close();
    }

    [AvaloniaFact]
    public void ReleaseOutsideTheViewportStillArrivesThroughCapture()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        ViewportPanel viewport = FindViewport(window);
        viewModel.TogglePlayCommand.Execute(null);
        InputState input = viewModel.PlayInput!;
        Point inside = ToWindow(viewport, window, new Point(50.0, 50.0));
        Point outside = new(WindowWidth - 5.0, WindowHeight - 5.0);

        window.MouseDown(inside, AvaloniaMouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.True(input.IsDown(EngineMouseButton.Left));

        window.MouseMove(outside, RawInputModifiers.LeftMouseButton);
        window.MouseUp(outside, AvaloniaMouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.False(input.IsDown(EngineMouseButton.Left));
        Assert.True(input.WasReleased(EngineMouseButton.Left));
        viewModel.TogglePlayCommand.Execute(null);
        window.Close();
    }

    [AvaloniaFact]
    public void FKeyDuringPlayGoesToTheGameNotTheCamera()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        ViewportPanel viewport = FindViewport(window);
        viewModel.TogglePlayCommand.Execute(null);
        Point inside = ToWindow(viewport, window, new Point(50.0, 50.0));
        window.MouseDown(inside, AvaloniaMouseButton.Left, RawInputModifiers.None);
        window.MouseUp(inside, AvaloniaMouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.True(viewport.IsFocused);
        int viewVersion = viewModel.ViewVersion;

        window.KeyPress(Key.F, RawInputModifiers.None, PhysicalKey.F, null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.PlayInput!.IsDown(LuauEngine.Runtime.Key.F));
        Assert.Equal(viewVersion, viewModel.ViewVersion);
        window.KeyRelease(Key.F, RawInputModifiers.None, PhysicalKey.F, null);
        viewModel.TogglePlayCommand.Execute(null);
        window.Close();
    }

    private static ViewportPanel FindViewport(MainWindow window)
    {
        return window.GetVisualDescendants().OfType<ViewportPanel>().Single();
    }

    private static Point ToWindow(ViewportPanel viewport, MainWindow window, Point local)
    {
        Point? windowPoint = viewport.TranslatePoint(local, window);
        Assert.NotNull(windowPoint);
        return windowPoint.Value;
    }
}
