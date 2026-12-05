using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using Vector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Views;

// orbit, pan, zoom and frame for the editor camera. right-drag or alt+left-drag orbits,
// middle-drag or shift+right-drag pans, the wheel zooms, F frames the selection
public partial class ViewportPanel
{
    public const double OrbitDegreesPerPixel = 0.3;

    private const double RadiansPerDegree = Math.PI / 180.0;

    private readonly HashSet<Key> flyKeys = new();
    private ViewportDragMode dragMode = ViewportDragMode.None;
    private Point lastDragPoint;

    // tool drag state: the grab height for free drags and the axis/ring parameters for gizmo drags
    private double moveDragPlaneY;
    private double lastAxisParameter;
    private double lastRingAngle = double.NaN;
    private Vector3 lastPlaneHit;

    public ViewportDragMode DragMode => dragMode;

    private void InitialiseToolInput()
    {
    }

    protected override void OnLostFocus(RoutedEventArgs e)
    {
        base.OnLostFocus(e);
        flyKeys.Clear();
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
        if (pressProperties.IsLeftButtonPressed
            && e.KeyModifiers == KeyModifiers.None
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
        if (dragMode == ViewportDragMode.ToolDrag)
        {
            ApplyToolDrag(delta, point);
        }

        lastDragPoint = point;
        EditorCamera camera = viewModel.EditorCamera;
        if (dragMode == ViewportDragMode.ToolDrag)
        {
            e.Handled = true;
            return;
        }

        if (dragMode == ViewportDragMode.Orbit)
        {
            double deltaYaw = delta.X * OrbitDegreesPerPixel;
            double deltaPitch = delta.Y * OrbitDegreesPerPixel;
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

        Point wheelPoint = e.GetPosition(this);
        QueueCameraZoom(viewModel.EditorCamera, e.Delta.Y, wheelPoint);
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

    private bool TryBeginToolInteraction(PointerPressedEventArgs e)
    {
        if (viewModel is null)
        {
            return false;
        }

        Point point = e.GetPosition(this);
        double width = Bounds.Width;
        double height = Bounds.Height;

        if (!viewModel.IsSelectTool)
        {
            int gizmoAxis = HitTestGizmo(point);
            if (gizmoAxis >= 0)
            {
                activeGizmoAxis = gizmoAxis;
                BeginToolDrag(point);
                return true;
            }
        }

        activeGizmoAxis = -1;

        bool additive = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        viewModel.SelectAt(point.X, point.Y, width, height, additive);
        if (additive || viewModel.IsSelectTool)
        {
            return true;
        }

        if (viewModel.SelectedNode is null || viewModel.SelectedNode.IsSceneRoot)
        {
            return true;
        }

        BeginToolDrag(point);
        return true;
    }

    private void BeginToolDrag(Point point)
    {
        if (viewModel is null)
        {
            return;
        }

        moveDragPlaneY = viewModel.SelectedNode!.Transform.PositionY;
        lastDragPoint = point;
        lastRingAngle = double.NaN;
        if (activeGizmoAxis >= 0)
        {
            SceneObject sceneObject = viewModel.SelectedNode.RequireSceneObject();
            Matrix4x4 world = SceneFraming.WorldMatrix(viewModel.Document, sceneObject);
            Ray3 ray = viewModel.EditorCamera.ScreenPointToRay(
                point.X, point.Y, Bounds.Width, Bounds.Height);
            if (viewModel.IsRotateTool)
            {
                lastRingAngle = RingAngle(ray, world.Translation, activeGizmoAxis, world);
            }
            else if (activeGizmoAxis >= 3)
            {
                Vector3 normal = PlaneDragNormal(activeGizmoAxis, world);
                double? hit = RayPlaneHit(ray, world.Translation, normal);
                lastPlaneHit = hit is null ? world.Translation : ray.At(hit.Value);
            }
            else
            {
                Vector3 axisDirection = AxisDirectionInWorld(activeGizmoAxis, world);
                lastAxisParameter = ClosestParameterOnAxis(ray, world.Translation, axisDirection);
            }
        }

        dragMode = ViewportDragMode.ToolDrag;
    }

    private void ApplyToolDrag(Vector delta, Point point)
    {
        if (viewModel is null || viewModel.SelectedNode is null)
        {
            return;
        }

        SceneObject sceneObject = viewModel.SelectedNode.RequireSceneObject();
        Matrix4x4 world = SceneFraming.WorldMatrix(viewModel.Document, sceneObject);
        Vector3 center = world.Translation;
        Ray3 ray = viewModel.EditorCamera.ScreenPointToRay(
            point.X, point.Y, Bounds.Width, Bounds.Height);

        if (viewModel.IsMoveTool)
        {
            ApplyMoveToolDrag(ray, center, world);
        }
        else if (viewModel.IsRotateTool)
        {
            ApplyRotateToolDrag(ray, center, world, delta);
        }
        else if (viewModel.IsScaleTool)
        {
            ApplyScaleToolDrag(ray, center, world, delta);
        }
    }

    private void ApplyMoveToolDrag(Ray3 ray, Vector3 center, Matrix4x4 world)
    {
        if (activeGizmoAxis >= 3)
        {
            Vector3 normal = PlaneDragNormal(activeGizmoAxis, world);
            double? hit = RayPlaneHit(ray, center, normal);
            if (hit is not null)
            {
                Vector3 onPlane = ray.At(hit.Value);
                viewModel!.MoveSelectionBy(onPlane - lastPlaneHit);
                lastPlaneHit = onPlane;
            }

            return;
        }

        if (activeGizmoAxis >= 0)
        {
            Vector3 axisDirection = AxisDirectionInWorld(activeGizmoAxis, world);
            double parameter = ClosestParameterOnAxis(ray, center, axisDirection);
            double dragDistance = parameter - lastAxisParameter;
            lastAxisParameter = parameter;
            viewModel!.MoveSelectionAlongAxis(axisDirection * (float)dragDistance);
            return;
        }

        Ray3 startRay = viewModel!.EditorCamera.ScreenPointToRay(
            lastDragPoint.X, lastDragPoint.Y, Bounds.Width, Bounds.Height);
        Vector3 planeNormal = viewModel.EditorCamera.Forward;
        double? startHit = RayPlaneHit(startRay, center, planeNormal);
        double? endHit = RayPlaneHit(ray, center, planeNormal);
        if (startHit is not null && endHit is not null)
        {
            Vector3 drag = ray.At(endHit.Value) - startRay.At(startHit.Value);
            viewModel.MoveSelectionBy(drag);
        }
    }

    private void ApplyRotateToolDrag(Ray3 ray, Vector3 center, Matrix4x4 world, Vector delta)
    {
        if (activeGizmoAxis >= 0)
        {
            double angle = RingAngle(ray, center, activeGizmoAxis, world);
            if (!double.IsNaN(angle) && !double.IsNaN(lastRingAngle))
            {
                double deltaRadians = angle - lastRingAngle;
                while (deltaRadians > Math.PI)
                {
                    deltaRadians -= 2.0 * Math.PI;
                }

                while (deltaRadians < -Math.PI)
                {
                    deltaRadians += 2.0 * Math.PI;
                }

                Vector3 worldAxis = AxisDirectionInWorld(activeGizmoAxis, world);
                viewModel!.RotateSelectionAroundAxis(
                    activeGizmoAxis,
                    deltaRadians * 180.0 / Math.PI,
                    worldAxis);
            }

            lastRingAngle = angle;
            return;
        }

        viewModel!.RotateSelectionBy(delta.X * 0.5);
    }

    private void ApplyScaleToolDrag(Ray3 ray, Vector3 center, Matrix4x4 world, Vector delta)
    {
        if (activeGizmoAxis >= 0)
        {
            Vector3 axisDirection = AxisDirectionInWorld(activeGizmoAxis, world);
            double parameter = ClosestParameterOnAxis(ray, center, axisDirection);
            double dragDistance = parameter - lastAxisParameter;
            lastAxisParameter = parameter;
            viewModel!.ScaleSelectionAlongAxis(activeGizmoAxis, 1.0 + (dragDistance * 0.4));
            return;
        }

        viewModel!.ScaleSelectionBy(1.0 + (delta.X * 0.005));
    }

    private static Vector3 AxisDirectionInWorld(int axis, Matrix4x4 world)
    {
        Vector3[] axes = { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ };
        return Vector3.Normalize(Vector3.TransformNormal(axes[axis], world));
    }

    // handles 3-5 drag in the plane perpendicular to axes 0-2; the ball uses the camera plane
    private Vector3 PlaneDragNormal(int handle, Matrix4x4 world)
    {
        if (handle == 6)
        {
            return viewModel!.EditorCamera.Forward;
        }

        return AxisDirectionInWorld(handle - 3, world);
    }

    private static double? RayPlaneHit(Ray3 ray, Vector3 planePoint, Vector3 planeNormal)
    {
        float denominator = Vector3.Dot(ray.Direction, planeNormal);
        if (Math.Abs(denominator) < 1e-6f)
        {
            return null;
        }

        double distance = Vector3.Dot(planePoint - ray.Origin, planeNormal) / denominator;
        return distance > 0.0 ? distance : null;
    }

    // the angle around a rotation ring where the mouse ray meets the ring's plane
    private double RingAngle(Ray3 ray, Vector3 center, int axis, Matrix4x4 world)
    {
        Vector3 normal = AxisDirectionInWorld(axis, world);
        double? hit = RayPlaneHit(ray, center, normal);
        if (hit is null)
        {
            return double.NaN;
        }

        Vector3 onPlane = ray.At(hit.Value) - center;
        Vector3[] axes = { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ };
        Vector3 u = Vector3.Normalize(Vector3.TransformNormal(axes[(axis + 1) % 3], world));
        Vector3 v = Vector3.Normalize(Vector3.TransformNormal(axes[(axis + 2) % 3], world));
        return Math.Atan2(Vector3.Dot(onPlane, v), Vector3.Dot(onPlane, u));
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
