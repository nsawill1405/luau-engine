using Avalonia;
using Avalonia.Input;
using LuauEngine.Editor.Core.Camera;

namespace LuauEngine.Editor.Views;

// orbit, pan, zoom and frame for the editor camera. right-drag or alt+left-drag orbits,
// middle-drag or shift+right-drag pans, the wheel zooms, F frames the selection
public partial class ViewportPanel
{
    public const double OrbitDegreesPerPixel = 0.3;

    private const double RadiansPerDegree = Math.PI / 180.0;

    private ViewportDragMode dragMode = ViewportDragMode.None;
    private Point lastDragPoint;

    public ViewportDragMode DragMode => dragMode;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        if (TryForwardPlayPointerPressed(e))
        {
            return;
        }

        if (viewModel is null || dragMode != ViewportDragMode.None)
        {
            return;
        }

        ViewportDragMode mode = ChooseDragMode(e.GetCurrentPoint(this).Properties, e.KeyModifiers);
        if (mode == ViewportDragMode.None)
        {
            return;
        }

        dragMode = mode;
        lastDragPoint = e.GetPosition(this);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (TryForwardPlayPointerMoved(e))
        {
            return;
        }

        if (viewModel is null || dragMode == ViewportDragMode.None)
        {
            return;
        }

        Point point = e.GetPosition(this);
        Vector delta = point - lastDragPoint;
        lastDragPoint = point;
        EditorCamera camera = viewModel.EditorCamera;
        if (dragMode == ViewportDragMode.Orbit)
        {
            double deltaYaw = delta.X * OrbitDegreesPerPixel;
            double deltaPitch = delta.Y * OrbitDegreesPerPixel;
            camera.Orbit(deltaYaw, deltaPitch);
        }
        else
        {
            PanByPixels(camera, delta);
        }

        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (TryForwardPlayPointerReleased(e))
        {
            return;
        }

        if (dragMode == ViewportDragMode.None)
        {
            return;
        }

        // the drag ends once every button that could have started it is up
        PointerPointProperties properties = e.GetCurrentPoint(this).Properties;
        bool anyDragButtonDown = properties.IsLeftButtonPressed
            || properties.IsRightButtonPressed
            || properties.IsMiddleButtonPressed;
        if (anyDragButtonDown)
        {
            return;
        }

        dragMode = ViewportDragMode.None;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        dragMode = ViewportDragMode.None;
        viewModel?.ReleasePlayMouseButtons();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (TryForwardPlayWheel(e))
        {
            return;
        }

        if (viewModel is null)
        {
            return;
        }

        viewModel.EditorCamera.Zoom(e.Delta.Y);
        e.Handled = true;
    }

    // key events only reach the viewport while it or a child has focus, so a focused TextBox never lands here
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        // while playing every key belongs to the game, so F must not frame the selection
        if (e.Handled || viewModel is null || viewModel.IsPlaying)
        {
            return;
        }

        bool isFrameKey = e.Key == Key.F && e.KeyModifiers == KeyModifiers.None;
        if (!isFrameKey)
        {
            return;
        }

        viewModel.FrameSelectionCommand.Execute(null);
        e.Handled = true;
    }

    private static ViewportDragMode ChooseDragMode(PointerPointProperties properties, KeyModifiers modifiers)
    {
        bool isShiftDown = modifiers.HasFlag(KeyModifiers.Shift);
        bool isAltDown = modifiers.HasFlag(KeyModifiers.Alt);
        if (properties.IsMiddleButtonPressed)
        {
            return ViewportDragMode.Pan;
        }

        if (properties.IsRightButtonPressed && isShiftDown)
        {
            return ViewportDragMode.Pan;
        }

        if (properties.IsRightButtonPressed)
        {
            return ViewportDragMode.Orbit;
        }

        if (properties.IsLeftButtonPressed && isAltDown)
        {
            return ViewportDragMode.Orbit;
        }

        return ViewportDragMode.None;
    }

    // scales pixels so the point under the cursor at the target's depth follows the cursor
    private void PanByPixels(EditorCamera camera, Vector delta)
    {
        double viewHeight = Bounds.Height;
        if (viewHeight <= 0.0)
        {
            return;
        }

        double halfFieldOfView = EditorCamera.FieldOfViewDegrees * 0.5 * RadiansPerDegree;
        double distancePerPixel = 2.0 * Math.Tan(halfFieldOfView) / viewHeight;
        double deltaRight = -delta.X * distancePerPixel;
        double deltaUp = delta.Y * distancePerPixel;
        camera.Pan(deltaRight, deltaUp);
    }
}
