using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using LuauEngine.Editor.Core.Camera;
using Vector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Views;

// interactive 3D XYZ orientation gizmo in the top-right corner of the viewport.
// axes project with the live camera orientation; clicking an axis aligns the camera
// (clicking an active axis flips to the opposite side), and dragging orbits around Target.
public partial class ViewportPanel
{
    private const double OrientationGizmoSize = 76.0;
    private const double OrientationCenter = OrientationGizmoSize * 0.5;
    private const double OrientationArmRadius = 24.0;
    private const double OrientationPositiveKnobRadius = 8.5;
    private const double OrientationNegativeKnobRadius = 5.5;
    private const double OrientationHitRadius = 11.0;
    private const double OrientationDragThreshold = 4.0;
    private const double OrientationOrbitSensitivity = 0.45;
    private const double OrientationSnapMatchTolerance = 2.0;

    private static readonly IBrush OrientationBackdropBrush = new SolidColorBrush(Color.Parse("#A8191A1F"));
    private static readonly IBrush OrientationBackdropHoverBrush = new SolidColorBrush(Color.Parse("#C422242B"));
    private static readonly IBrush OrientationRingBrush = new SolidColorBrush(Color.Parse("#30FFFFFF"));
    private static readonly IBrush OrientationCenterBrush = new SolidColorBrush(Color.Parse("#D8DCE6"));

    private static readonly OrientationAxisSpec[] OrientationAxes =
    {
        new("X", Vector3.UnitX, true, -90.0, 0.0, 1,
            new SolidColorBrush(Color.Parse("#F25C54")), Brushes.White),
        new("-X", -Vector3.UnitX, false, 90.0, 0.0, 0,
            new SolidColorBrush(Color.Parse("#F25C54")), Brushes.White),
        new("Y", Vector3.UnitY, true, 0.0, EditorCamera.MaximumPitchDegrees, 3,
            new SolidColorBrush(Color.Parse("#2ECC71")), new SolidColorBrush(Color.Parse("#081B10"))),
        new("-Y", -Vector3.UnitY, false, 0.0, EditorCamera.MinimumPitchDegrees, 2,
            new SolidColorBrush(Color.Parse("#2ECC71")), Brushes.White),
        new("Z", Vector3.UnitZ, true, 180.0, 0.0, 5,
            new SolidColorBrush(Color.Parse("#38A3FF")), Brushes.White),
        new("-Z", -Vector3.UnitZ, false, 0.0, 0.0, 4,
            new SolidColorBrush(Color.Parse("#38A3FF")), Brushes.White),
    };

    private readonly ProjectedOrientationHandle[] projectedOrientationHandles =
        new ProjectedOrientationHandle[OrientationAxes.Length];

    private bool isOrientationGizmoHovered;
    private int hoveredOrientationAxis = -1;
    private bool isOrientationPointerDown;
    private bool isOrientationDragging;
    private Point orientationPressPoint;
    private Point orientationLastPoint;

    private void InitialiseOrientationGizmo()
    {
        OrientationGizmoCanvas.PointerEntered += OnOrientationPointerEntered;
        OrientationGizmoCanvas.PointerExited += OnOrientationPointerExited;
        OrientationGizmoCanvas.PointerPressed += OnOrientationPointerPressed;
        OrientationGizmoCanvas.PointerMoved += OnOrientationPointerMoved;
        OrientationGizmoCanvas.PointerReleased += OnOrientationPointerReleased;
        OrientationGizmoCanvas.PointerCaptureLost += OnOrientationPointerCaptureLost;
    }

    private void UpdateOrientationGizmo()
    {
        if (OrientationGizmoCanvas is null)
        {
            return;
        }

        Vector3 right = viewModel?.EditorCamera.Right ?? Vector3.UnitX;
        Vector3 up = viewModel?.EditorCamera.Up ?? Vector3.UnitY;
        Vector3 forward = viewModel?.EditorCamera.Forward ?? Vector3.UnitZ;

        for (int index = 0; index < OrientationAxes.Length; index++)
        {
            OrientationAxisSpec spec = OrientationAxes[index];
            double sx = OrientationCenter + (Vector3.Dot(spec.Direction, right) * OrientationArmRadius);
            double sy = OrientationCenter - (Vector3.Dot(spec.Direction, up) * OrientationArmRadius);
            double depth = Vector3.Dot(spec.Direction, forward);
            projectedOrientationHandles[index] = new ProjectedOrientationHandle(index, new Point(sx, sy), depth);
        }

        // back-to-front painter order: larger dot(axis, forward) is farther into the screen
        Array.Sort(projectedOrientationHandles, (a, b) => b.Depth.CompareTo(a.Depth));
        OrientationGizmoCanvas.Children.Clear();
        AddOrientationBackdrop();

        foreach (ProjectedOrientationHandle handle in projectedOrientationHandles)
        {
            AddOrientationHandle(handle);
        }

        Ellipse centerDot = new() { Width = 5.0, Height = 5.0, Fill = OrientationCenterBrush };
        Canvas.SetLeft(centerDot, OrientationCenter - 2.5);
        Canvas.SetTop(centerDot, OrientationCenter - 2.5);
        OrientationGizmoCanvas.Children.Add(centerDot);
    }

    private void AddOrientationBackdrop()
    {
        Ellipse backdrop = new()
        {
            Width = OrientationGizmoSize - 4.0,
            Height = OrientationGizmoSize - 4.0,
            Fill = isOrientationGizmoHovered ? OrientationBackdropHoverBrush : OrientationBackdropBrush,
            Stroke = OrientationRingBrush,
            StrokeThickness = 1.0,
        };
        Canvas.SetLeft(backdrop, 2.0);
        Canvas.SetTop(backdrop, 2.0);
        OrientationGizmoCanvas.Children.Add(backdrop);
    }

    private void AddOrientationHandle(ProjectedOrientationHandle handle)
    {
        OrientationAxisSpec spec = OrientationAxes[handle.AxisIndex];
        bool isHovered = hoveredOrientationAxis == handle.AxisIndex;

        if (spec.IsPositive)
        {
            Line stem = new()
            {
                StartPoint = new Point(OrientationCenter, OrientationCenter),
                EndPoint = handle.Position,
                Stroke = spec.Color,
                StrokeThickness = isHovered ? 2.6 : 2.0,
                StrokeLineCap = PenLineCap.Round,
                Opacity = handle.Depth > 0.25 ? 0.55 : 0.95,
            };
            OrientationGizmoCanvas.Children.Add(stem);
        }

        double radius = (spec.IsPositive ? OrientationPositiveKnobRadius : OrientationNegativeKnobRadius)
            + (isHovered ? 1.0 : 0.0);
        double strokeWidth = 1.6;
        if (spec.IsPositive)
        {
            strokeWidth = isHovered ? 1.8 : 0.0;
        }

        Grid knob = new()
        {
            Width = radius * 2.0,
            Height = radius * 2.0,
            Opacity = handle.Depth > 0.35 ? 0.65 : 1.0,
        };
        knob.Children.Add(new Ellipse
        {
            Fill = spec.IsPositive ? spec.Color : OrientationBackdropBrush,
            Stroke = isHovered ? Brushes.White : spec.Color,
            StrokeThickness = strokeWidth,
        });

        if (spec.IsPositive || isHovered)
        {
            knob.Children.Add(new TextBlock
            {
                Text = spec.Label,
                FontSize = spec.IsPositive ? 9.5 : 7.5,
                FontWeight = FontWeight.Bold,
                Foreground = spec.IsPositive ? spec.LabelColor : Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        Canvas.SetLeft(knob, handle.Position.X - radius);
        Canvas.SetTop(knob, handle.Position.Y - radius);
        OrientationGizmoCanvas.Children.Add(knob);
    }

    // public helper used by UI tests to locate a projected handle inside the gizmo canvas
    public Point GetOrientationHandlePoint(string axisLabel)
    {
        UpdateOrientationGizmo();
        foreach (ProjectedOrientationHandle handle in projectedOrientationHandles)
        {
            if (OrientationAxes[handle.AxisIndex].Label == axisLabel)
            {
                return handle.Position;
            }
        }

        throw new ArgumentException("Unknown orientation axis: " + axisLabel, nameof(axisLabel));
    }

    private int HitTestOrientationAxis(Point point)
    {
        for (int index = projectedOrientationHandles.Length - 1; index >= 0; index--)
        {
            ProjectedOrientationHandle handle = projectedOrientationHandles[index];
            double dx = point.X - handle.Position.X;
            double dy = point.Y - handle.Position.Y;
            if ((dx * dx) + (dy * dy) <= OrientationHitRadius * OrientationHitRadius)
            {
                return handle.AxisIndex;
            }
        }

        return -1;
    }

    private void OnOrientationPointerEntered(object? sender, PointerEventArgs e)
    {
        isOrientationGizmoHovered = true;
        UpdateOrientationHover(e.GetPosition(OrientationGizmoCanvas));
    }

    private void OnOrientationPointerExited(object? sender, PointerEventArgs e)
    {
        isOrientationGizmoHovered = false;
        hoveredOrientationAxis = -1;
        OrientationGizmoCanvas.Cursor = Cursor.Default;
        UpdateOrientationGizmo();
    }

    private void OnOrientationPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (viewModel is null || viewModel.IsPlaying)
        {
            return;
        }

        PointerPoint point = e.GetCurrentPoint(OrientationGizmoCanvas);
        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        isOrientationPointerDown = true;
        isOrientationDragging = false;
        orientationPressPoint = point.Position;
        orientationLastPoint = point.Position;
        e.Pointer.Capture(OrientationGizmoCanvas);
        e.Handled = true;
    }

    private void OnOrientationPointerMoved(object? sender, PointerEventArgs e)
    {
        Point point = e.GetPosition(OrientationGizmoCanvas);
        if (!isOrientationPointerDown || viewModel is null)
        {
            UpdateOrientationHover(point);
            return;
        }

        Vector fromPress = point - orientationPressPoint;
        if (!isOrientationDragging
            && ((fromPress.X * fromPress.X) + (fromPress.Y * fromPress.Y))
                >= OrientationDragThreshold * OrientationDragThreshold)
        {
            isOrientationDragging = true;
            CancelCameraSnap();
            if (viewModel.UseSceneCamera)
            {
                viewModel.UseSceneCamera = false;
            }
        }

        if (isOrientationDragging)
        {
            Vector delta = point - orientationLastPoint;
            viewModel.EditorCamera.Orbit(
                delta.X * OrientationOrbitSensitivity,
                delta.Y * OrientationOrbitSensitivity);
            UpdateOrientationGizmo();
        }

        orientationLastPoint = point;
        e.Handled = true;
    }

    private void OnOrientationPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!isOrientationPointerDown)
        {
            return;
        }

        Point releasePoint = e.GetPosition(OrientationGizmoCanvas);
        bool wasDragging = isOrientationDragging;
        isOrientationPointerDown = false;
        isOrientationDragging = false;
        e.Pointer.Capture(null);

        if (!wasDragging && viewModel is not null && !viewModel.IsPlaying)
        {
            int axisIndex = HitTestOrientationAxis(releasePoint);
            if (axisIndex >= 0)
            {
                AlignCameraToOrientationAxis(axisIndex);
            }
        }

        UpdateOrientationHover(releasePoint);
        e.Handled = true;
    }

    private void OnOrientationPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        isOrientationPointerDown = false;
        isOrientationDragging = false;
    }

    private void UpdateOrientationHover(Point point)
    {
        int hit = HitTestOrientationAxis(point);
        if (hit == hoveredOrientationAxis && OrientationGizmoCanvas.Children.Count > 0)
        {
            return;
        }

        hoveredOrientationAxis = hit;
        OrientationGizmoCanvas.Cursor = hit >= 0 ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
        UpdateOrientationGizmo();
    }

    private void AlignCameraToOrientationAxis(int axisIndex)
    {
        if (viewModel is null)
        {
            return;
        }

        if (viewModel.UseSceneCamera)
        {
            viewModel.UseSceneCamera = false;
        }

        OrientationAxisSpec spec = OrientationAxes[axisIndex];
        EditorCamera camera = viewModel.EditorCamera;
        bool isVerticalAxis = spec.Label is "Y" or "-Y";
        double targetYaw = isVerticalAxis ? camera.YawDegrees : spec.TargetYawDegrees;
        double targetPitch = spec.TargetPitchDegrees;

        double yawDifference = Math.Abs(EditorCamera.ShortestAngleDelta(camera.YawDegrees, targetYaw));
        bool alreadyAligned = Math.Abs(camera.PitchDegrees - targetPitch) < OrientationSnapMatchTolerance
            && (isVerticalAxis || yawDifference < OrientationSnapMatchTolerance);
        if (alreadyAligned)
        {
            OrientationAxisSpec opposite = OrientationAxes[spec.OppositeIndex];
            targetYaw = isVerticalAxis ? camera.YawDegrees : opposite.TargetYawDegrees;
            targetPitch = opposite.TargetPitchDegrees;
        }

        SnapCameraToAngles(targetYaw, targetPitch);
    }

    private readonly record struct OrientationAxisSpec(
        string Label,
        Vector3 Direction,
        bool IsPositive,
        double TargetYawDegrees,
        double TargetPitchDegrees,
        int OppositeIndex,
        IBrush Color,
        IBrush LabelColor);

    private readonly record struct ProjectedOrientationHandle(
        int AxisIndex,
        Point Position,
        double Depth);
}
