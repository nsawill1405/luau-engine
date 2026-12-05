using Avalonia;
using Avalonia.Input;
using Avalonia.Threading;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.ViewModels;

namespace LuauEngine.Editor.Views;

// orbit, pan, zoom and frame for the editor camera. right-drag or alt+left-drag orbits,
// middle-drag or shift+right-drag pans, the wheel zooms, F frames the selection
public partial class ViewportPanel
{
    public const double OrbitDegreesPerPixel = 0.3;

    private const double RadiansPerDegree = Math.PI / 180.0;

    private readonly HashSet<Key> flyKeys = new();
    private readonly DispatcherTimer flyTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private ViewportDragMode dragMode = ViewportDragMode.None;
    private Point lastDragPoint;

    // tool drag state: the grab height for free drags and the axis/ring parameters for gizmo drags
    private double moveDragPlaneY;
    private double lastAxisParameter;
    private double lastRingAngle = double.NaN;
    private System.Numerics.Vector3 lastPlaneHit;

    public ViewportDragMode DragMode => dragMode;

    private void InitialiseToolInput()
    {
        flyTimer.Tick += OnFlyTimerTick;
        flyTimer.Start();
    }

    // unity-style fly: while the viewport has focus, wasd moves with the view, q and e sink and rise
    private void OnFlyTimerTick(object? sender, EventArgs e)
    {
        if (flyKeys.Count == 0 || viewModel is null || viewModel.IsPlaying || !IsKeyboardFocusWithin)
        {
            return;
        }

        EditorCamera camera = viewModel.EditorCamera;
        System.Numerics.Vector3 move = System.Numerics.Vector3.Zero;
        if (flyKeys.Contains(Key.W) || flyKeys.Contains(Key.Up))
        {
            move += camera.Forward;
        }

        if (flyKeys.Contains(Key.S) || flyKeys.Contains(Key.Down))
        {
            move -= camera.Forward;
        }

        if (flyKeys.Contains(Key.D) || flyKeys.Contains(Key.Right))
        {
            move += camera.Right;
        }

        if (flyKeys.Contains(Key.A) || flyKeys.Contains(Key.Left))
        {
            move -= camera.Right;
        }

        if (flyKeys.Contains(Key.E))
        {
            move += System.Numerics.Vector3.UnitY;
        }

        if (flyKeys.Contains(Key.Q))
        {
            move -= System.Numerics.Vector3.UnitY;
        }

        if (move == System.Numerics.Vector3.Zero)
        {
            return;
        }

        // speed scales with distance so it feels the same zoomed in or out; shift hurries
        float speed = (float)(camera.Distance * 0.9 * (flyTimer.Interval.TotalSeconds / 0.033) * 0.033);
        if (flyKeys.Contains(Key.LeftShift) || flyKeys.Contains(Key.RightShift))
        {
            speed *= 3f;
        }

        camera.Move(System.Numerics.Vector3.Normalize(move) * speed);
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
            // first-person look: drag right to look right, drag up to look up
            double deltaYaw = delta.X * OrbitDegreesPerPixel;
            double deltaPitch = delta.Y * OrbitDegreesPerPixel;
            camera.Look(deltaYaw, deltaPitch);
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

        Point wheelPoint = e.GetPosition(this);
        Ray3 cursorRay = viewModel.EditorCamera.ScreenPointToRay(wheelPoint.X, wheelPoint.Y, Bounds.Width, Bounds.Height);
        viewModel.EditorCamera.ZoomAt(e.Delta.Y, cursorRay);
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

        if (e.Key == Key.F && e.KeyModifiers == KeyModifiers.None)
        {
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

    // returns true when the press was used by a tool, either picking or starting a drag
    private bool TryBeginToolInteraction(PointerPressedEventArgs e)
    {
        if (viewModel is null)
        {
            return false;
        }

        Point point = e.GetPosition(this);
        double width = Bounds.Width;
        double height = Bounds.Height;

        // a gizmo handle under the cursor wins over everything else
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

        // every tool picks first: clicking an object selects it, clicking empty space picks the scene root.
        // ctrl+click is a pure selection gesture that toggles objects in the multi-selection
        bool additive = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        viewModel.SelectAt(point.X, point.Y, width, height, additive);
        if (additive)
        {
            return true;
        }

        if (viewModel.IsSelectTool)
        {
            return true;
        }

        // move, rotate and scale drag the selection; the root has no transform to drag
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
            LuauEngine.Scene.SceneObject sceneObject = viewModel.SelectedNode.RequireSceneObject();
            System.Numerics.Matrix4x4 world = LuauEngine.Editor.Core.Camera.SceneFraming.WorldMatrix(viewModel.Document, sceneObject);
            Ray3 ray = viewModel.EditorCamera.ScreenPointToRay(point.X, point.Y, Bounds.Width, Bounds.Height);
            if (viewModel.IsRotateTool)
            {
                lastRingAngle = RingAngle(ray, world.Translation, activeGizmoAxis, world);
            }
            else if (activeGizmoAxis >= 3)
            {
                System.Numerics.Vector3 normal = PlaneDragNormal(activeGizmoAxis, world);
                double? hit = RayPlaneHit(ray, world.Translation, normal);
                lastPlaneHit = hit is null ? world.Translation : ray.At(hit.Value);
            }
            else
            {
                lastAxisParameter = ClosestParameterOnAxis(ray, world.Translation, AxisDirectionInWorld(activeGizmoAxis, world));
            }
        }

        dragMode = ViewportDragMode.ToolDrag;
    }

    // gizmo drags work in 3d: move and scale project the mouse ray onto the axis line itself,
    // rotate measures the angle around the ring on the ring's own plane
    private void ApplyToolDrag(Vector delta, Point point)
    {
        if (viewModel is null || viewModel.SelectedNode is null)
        {
            return;
        }

        LuauEngine.Scene.SceneObject sceneObject = viewModel.SelectedNode.RequireSceneObject();
        System.Numerics.Matrix4x4 world = LuauEngine.Editor.Core.Camera.SceneFraming.WorldMatrix(viewModel.Document, sceneObject);
        System.Numerics.Vector3 center = world.Translation;
        Ray3 ray = viewModel.EditorCamera.ScreenPointToRay(point.X, point.Y, Bounds.Width, Bounds.Height);

        if (viewModel.IsMoveTool)
        {
            if (activeGizmoAxis >= 3)
            {
                // plane handles and the centre ball drag on their own plane through the object
                System.Numerics.Vector3 normal = PlaneDragNormal(activeGizmoAxis, world);
                double? hit = RayPlaneHit(ray, center, normal);
                if (hit is not null)
                {
                    System.Numerics.Vector3 onPlane = ray.At(hit.Value);
                    viewModel.MoveSelectionBy(onPlane - lastPlaneHit);
                    lastPlaneHit = onPlane;
                }

                return;
            }

            if (activeGizmoAxis >= 0)
            {
                System.Numerics.Vector3 axisDirection = AxisDirectionInWorld(activeGizmoAxis, world);
                double parameter = ClosestParameterOnAxis(ray, center, axisDirection);
                double dragDistance = parameter - lastAxisParameter;
                lastAxisParameter = parameter;
                viewModel.MoveSelectionAlongAxis(axisDirection * (float)dragDistance);
                return;
            }

            // free drag slides on the camera-facing plane through the object
            Ray3 startRay = viewModel.EditorCamera.ScreenPointToRay(lastDragPoint.X, lastDragPoint.Y, Bounds.Width, Bounds.Height);
            System.Numerics.Vector3 planeNormal = viewModel.EditorCamera.Forward;
            double? startHit = RayPlaneHit(startRay, center, planeNormal);
            double? endHit = RayPlaneHit(ray, center, planeNormal);
            if (startHit is not null && endHit is not null)
            {
                System.Numerics.Vector3 drag = ray.At(endHit.Value) - startRay.At(startHit.Value);
                viewModel.MoveSelectionBy(drag);
            }
        }
        else if (viewModel.IsRotateTool)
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

                    viewModel.RotateSelectionAroundAxis(activeGizmoAxis, deltaRadians * 180.0 / Math.PI, AxisDirectionInWorld(activeGizmoAxis, world));
                }

                lastRingAngle = angle;
                return;
            }

            viewModel.RotateSelectionBy(delta.X * 0.5);
        }
        else if (viewModel.IsScaleTool)
        {
            if (activeGizmoAxis >= 0)
            {
                System.Numerics.Vector3 axisDirection = AxisDirectionInWorld(activeGizmoAxis, world);
                double parameter = ClosestParameterOnAxis(ray, center, axisDirection);
                double dragDistance = parameter - lastAxisParameter;
                lastAxisParameter = parameter;
                viewModel.ScaleSelectionAlongAxis(activeGizmoAxis, 1.0 + dragDistance * 0.4);
                return;
            }

            viewModel.ScaleSelectionBy(1.0 + delta.X * 0.005);
        }
    }

    private static System.Numerics.Vector3 AxisDirectionInWorld(int axis, System.Numerics.Matrix4x4 world)
    {
        System.Numerics.Vector3[] axes =
        {
            System.Numerics.Vector3.UnitX,
            System.Numerics.Vector3.UnitY,
            System.Numerics.Vector3.UnitZ,
        };
        return System.Numerics.Vector3.Normalize(System.Numerics.Vector3.TransformNormal(axes[axis], world));
    }

    // handles 3-5 drag in the plane perpendicular to axes 0-2; the ball uses the camera plane
    private System.Numerics.Vector3 PlaneDragNormal(int handle, System.Numerics.Matrix4x4 world)
    {
        if (handle == 6)
        {
            return viewModel!.EditorCamera.Forward;
        }

        return AxisDirectionInWorld(handle - 3, world);
    }

    private static double? RayPlaneHit(Ray3 ray, System.Numerics.Vector3 planePoint, System.Numerics.Vector3 planeNormal)
    {
        float denominator = System.Numerics.Vector3.Dot(ray.Direction, planeNormal);
        if (Math.Abs(denominator) < 1e-6f)
        {
            return null;
        }

        double distance = System.Numerics.Vector3.Dot(planePoint - ray.Origin, planeNormal) / denominator;
        return distance > 0.0 ? distance : null;
    }

    // the angle around a rotation ring where the mouse ray meets the ring's plane
    private double RingAngle(Ray3 ray, System.Numerics.Vector3 center, int axis, System.Numerics.Matrix4x4 world)
    {
        System.Numerics.Vector3 normal = AxisDirectionInWorld(axis, world);
        double? hit = RayPlaneHit(ray, center, normal);
        if (hit is null)
        {
            return double.NaN;
        }

        System.Numerics.Vector3 onPlane = ray.At(hit.Value) - center;
        System.Numerics.Vector3[] axes =
        {
            System.Numerics.Vector3.UnitX,
            System.Numerics.Vector3.UnitY,
            System.Numerics.Vector3.UnitZ,
        };
        System.Numerics.Vector3 u = System.Numerics.Vector3.Normalize(
            System.Numerics.Vector3.TransformNormal(axes[(axis + 1) % 3], world));
        System.Numerics.Vector3 v = System.Numerics.Vector3.Normalize(
            System.Numerics.Vector3.TransformNormal(axes[(axis + 2) % 3], world));
        return Math.Atan2(
            System.Numerics.Vector3.Dot(onPlane, v),
            System.Numerics.Vector3.Dot(onPlane, u));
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
