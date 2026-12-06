using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Views;

// pointer and keyboard routing for editor camera orbit/pan/zoom/frame and gizmo tool interaction.
// anchored gizmo drag math lives in ViewportPanel.ToolDrag.cs.
public partial class ViewportPanel
{
    public const double OrbitDegreesPerPixel = 0.3;

    private const double RadiansPerDegree = Math.PI / 180.0;

    private readonly HashSet<Key> flyKeys = new();
    private ViewportDragMode dragMode = ViewportDragMode.None;
    private Point lastDragPoint;
    private Point rightPressPoint;
    private bool rightDragExceededThreshold;
    private bool orbitStartedWithRightButton;

    public ViewportDragMode DragMode => dragMode;

    private void InitialiseToolInput()
    {
        // gui elements sit behind the viewport chrome (camera pill) at the edges, and a press
        // landing on a button there is otherwise swallowed before the bubble reaches the panel.
        // the tunnel pass only claims presses that actually hit a gui element and leaves the rest
        // for the overlay buttons.
        AddHandler(
            InputElement.PointerPressedEvent,
            OnTunnelScreenGuiPress,
            RoutingStrategies.Tunnel);
    }

    private void OnTunnelScreenGuiPress(object? sender, PointerPressedEventArgs e)
    {
        if (e.Handled || viewModel is null || dragMode != ViewportDragMode.None || !viewModel.CanEditScene)
        {
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        if (TryBeginTilemapPaint(e.GetPosition(this)))
        {
            dragMode = ViewportDragMode.TilemapPaint;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (TryBeginScreenGuiInteraction(e.GetPosition(this)))
        {
            e.Pointer.Capture(this);
            e.Handled = true;
        }
    }

    private bool TryBeginTilemapPaint(Point point)
    {
        return viewModel is not null
            && viewModel.IsTilemapSelected
            && viewModel.IsSelectTool
            && viewModel.TryBeginTilemapPaint(point.X, point.Y, Bounds.Width, Bounds.Height);
    }

    protected override void OnLostFocus(RoutedEventArgs e)
    {
        base.OnLostFocus(e);
        flyKeys.Clear();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (hoveredGizmoAxis >= 0 && dragMode == ViewportDragMode.None)
        {
            hoveredGizmoAxis = -1;
            Cursor = Cursor.Default;
            UpdateGizmos();
        }
    }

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

        PointerPointProperties pressProperties = e.GetCurrentPoint(this).Properties;
        bool toolModifiers = e.KeyModifiers == KeyModifiers.None || e.KeyModifiers == KeyModifiers.Control;
        if (pressProperties.IsLeftButtonPressed
            && toolModifiers
            && viewModel.CanEditScene
            && TryBeginToolInteraction(e))
        {
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        ViewportDragMode mode = ChooseDragMode(pressProperties, e.KeyModifiers);
        if (mode == ViewportDragMode.None)
        {
            return;
        }

        CancelCameraSnap();
        dragMode = mode;
        lastDragPoint = e.GetPosition(this);
        if (mode == ViewportDragMode.Orbit && pressProperties.IsRightButtonPressed)
        {
            orbitStartedWithRightButton = true;
            rightPressPoint = e.GetPosition(this);
            rightDragExceededThreshold = false;
        }
        else
        {
            orbitStartedWithRightButton = false;
        }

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

        if (viewModel is null)
        {
            return;
        }

        Point point = e.GetPosition(this);
        if (dragMode == ViewportDragMode.None)
        {
            UpdateGizmoHover(point);
            return;
        }

        Vector delta = point - lastDragPoint;
        if (dragMode == ViewportDragMode.ToolDrag)
        {
            ApplyToolDrag(point);
            lastDragPoint = point;
            e.Handled = true;
            return;
        }

        if (dragMode == ViewportDragMode.MarqueeSelect)
        {
            UpdateMarquee(point);
            lastDragPoint = point;
            e.Handled = true;
            return;
        }

        if (dragMode == ViewportDragMode.TilemapPaint)
        {
            viewModel.ContinueTilemapPaint(point.X, point.Y, Bounds.Width, Bounds.Height);
            lastDragPoint = point;
            e.Handled = true;
            return;
        }

        if (dragMode is ViewportDragMode.GuiMove or ViewportDragMode.GuiResize)
        {
            ApplyScreenGuiDrag(point);
            lastDragPoint = point;
            e.Handled = true;
            return;
        }

        if (dragMode == ViewportDragMode.Orbit && orbitStartedWithRightButton)
        {
            Vector travel = point - rightPressPoint;
            if (Math.Abs(travel.X) >= 4.0 || Math.Abs(travel.Y) >= 4.0)
            {
                rightDragExceededThreshold = true;
            }
        }

        lastDragPoint = point;
        EditorCamera camera = viewModel.EditorCamera;
        if (dragMode == ViewportDragMode.Orbit)
        {
            double sensitivity = Math.Clamp(viewModel.CameraOrbitSensitivity, 0.1, 5.0);
            double deltaYaw = delta.X * OrbitDegreesPerPixel * sensitivity;
            double pitchSign = viewModel.InvertCameraY ? -1.0 : 1.0;
            double deltaPitch = delta.Y * OrbitDegreesPerPixel * sensitivity * pitchSign;
            QueueCameraLook(camera, deltaYaw, deltaPitch);
        }
        else
        {
            CancelCameraSnap();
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

        PointerPointProperties properties = e.GetCurrentPoint(this).Properties;
        bool anyDragButtonDown = properties.IsLeftButtonPressed
            || properties.IsRightButtonPressed
            || properties.IsMiddleButtonPressed;
        if (anyDragButtonDown)
        {
            return;
        }

        ViewportDragMode finishedMode = dragMode;
        bool wasRightClickOrbit = finishedMode == ViewportDragMode.Orbit && orbitStartedWithRightButton;
        dragMode = ViewportDragMode.None;
        orbitStartedWithRightButton = false;
        activeGizmoAxis = -1;
        dragSnapshots = Array.Empty<TransformDragSnapshot>();
        guiDragNode = null;
        guiDragHandle = -1;
        if (finishedMode == ViewportDragMode.TilemapPaint)
        {
            viewModel?.EndTilemapPaint();
        }

        if (finishedMode == ViewportDragMode.MarqueeSelect)
        {
            FinishMarquee(e.GetPosition(this));
        }

        if (wasRightClickOrbit && !rightDragExceededThreshold && viewModel is not null && !viewModel.IsPlaying)
        {
            ShowViewportContextMenu(rightPressPoint);
        }

        e.Pointer.Capture(null);
        UpdateGizmoHover(e.GetPosition(this));
        UpdateSceneGizmos();
        UpdateGizmos();
        UpdateScreenGuiOverlay();
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        dragMode = ViewportDragMode.None;
        activeGizmoAxis = -1;
        dragSnapshots = Array.Empty<TransformDragSnapshot>();
        guiDragNode = null;
        guiDragHandle = -1;
        HideMarqueeVisual();
        viewModel?.EndTilemapPaint();
        viewModel?.ReleasePlayMouseButtons();
        UpdateSceneGizmos();
        UpdateGizmos();
        UpdateScreenGuiOverlay();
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

        Point wheelPoint = e.GetPosition(this);
        double zoomSensitivity = Math.Clamp(viewModel.CameraZoomSensitivity, 0.1, 5.0);
        QueueCameraZoom(viewModel.EditorCamera, e.Delta.Y * zoomSensitivity, wheelPoint);
        e.Handled = true;
    }

    // key events only reach the viewport while it or a child has focus, so a focused TextBox never lands here
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || viewModel is null || viewModel.IsPlaying)
        {
            return;
        }

        if (e.Key == Key.F && e.KeyModifiers == KeyModifiers.None)
        {
            CancelCameraSnap();
            viewModel.FrameSelectionCommand.Execute(null);
            e.Handled = true;
            return;
        }

        flyKeys.Add(e.Key);
        e.Handled = true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        flyKeys.Remove(e.Key);
    }

    private void UpdateGizmoHover(Point point)
    {
        int hit = viewModel is not null && viewModel.CanEditScene && !viewModel.IsPlaying
            ? HitTestGizmo(point)
            : -1;
        if (hit == hoveredGizmoAxis)
        {
            return;
        }

        hoveredGizmoAxis = hit;
        Cursor = hit >= 0 ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
        UpdateGizmos();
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
