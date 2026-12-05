using Avalonia;
using Avalonia.Input;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using Vector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Views;

// anchored start-of-drag math for Move, Rotate, and Scale gizmos.
// freezing the drag origin, axis, and ring basis at press eliminates frame-to-frame
// feedback oscillation and ensures returning the cursor to the start returns the exact transform.
public partial class ViewportPanel
{
    private const double EdgeOnRingDotThreshold = 0.22;

    private IReadOnlyList<TransformDragSnapshot> dragSnapshots = Array.Empty<TransformDragSnapshot>();
    private Point dragStartPoint;
    private Vector3 dragStartCenter;
    private Vector3 dragStartAxis;
    private Vector3 dragStartU;
    private Vector3 dragStartV;
    private Vector3 dragStartPlaneNormal;
    private Vector3 dragStartPlaneHit;
    private double dragStartAxisLength = 1.0;
    private double dragStartAxisParameter;
    private double dragStartRingAngle = double.NaN;
    private double lastRingAngle = double.NaN;
    private double dragAccumulatedRingRadians;
    private bool dragUseScreenRotation;
    private Vector dragStartScreenTangent;

    private bool TryBeginToolInteraction(PointerPressedEventArgs e)
    {
        if (viewModel is null)
        {
            return false;
        }

        Point point = e.GetPosition(this);
        bool additive = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (!additive && TryBeginScreenGuiInteraction(point))
        {
            return true;
        }

        if (!viewModel.IsSelectTool)
        {
            int gizmoAxis = HitTestGizmo(point);
            if (gizmoAxis >= 0)
            {
                activeGizmoAxis = gizmoAxis;
                BeginToolDrag(point);
                UpdateGizmos();
                return true;
            }
        }

        activeGizmoAxis = -1;

        if (viewModel.IsSelectTool)
        {
            BeginMarquee(point, additive);
            return true;
        }

        viewModel.SelectAt(point.X, point.Y, Bounds.Width, Bounds.Height, additive);
        if (additive)
        {
            return true;
        }

        if (viewModel.SelectedNode is null || viewModel.SelectedNode.IsSceneRoot)
        {
            BeginMarquee(point, additive: false);
            return true;
        }

        BeginToolDrag(point);
        return true;
    }

    private void BeginToolDrag(Point point)
    {
        if (viewModel is null || viewModel.SelectedNode is null)
        {
            return;
        }

        dragSnapshots = viewModel.CaptureTransformDragSnapshots();
        SceneObject sceneObject = viewModel.SelectedNode.RequireSceneObject();
        Matrix4x4 world = SceneFraming.WorldMatrix(viewModel.Document, sceneObject);

        dragStartPoint = point;
        lastDragPoint = point;
        dragStartCenter = world.Translation;
        dragStartAxisLength = WorldLengthForPixels(dragStartCenter, GizmoAxisScreenLength);
        dragStartRingAngle = double.NaN;
        lastRingAngle = double.NaN;
        dragAccumulatedRingRadians = 0.0;
        dragUseScreenRotation = false;

        Ray3 ray = viewModel.EditorCamera.ScreenPointToRay(
            point.X, point.Y, Bounds.Width, Bounds.Height);

        if (activeGizmoAxis >= 0 && viewModel.IsRotateTool)
        {
            BeginRotateRingDrag(ray, point, world);
        }
        else if (activeGizmoAxis >= 3 || activeGizmoAxis < 0)
        {
            dragStartPlaneNormal = activeGizmoAxis >= 3
                ? PlaneDragNormal(activeGizmoAxis, world)
                : viewModel.EditorCamera.Forward;
            double? hit = RayPlaneHit(ray, dragStartCenter, dragStartPlaneNormal);
            dragStartPlaneHit = hit is null ? dragStartCenter : ray.At(hit.Value);
        }
        else
        {
            dragStartAxis = AxisDirectionInWorld(activeGizmoAxis, world);
            dragStartAxisParameter = ClosestParameterOnAxis(ray, dragStartCenter, dragStartAxis);
        }

        dragMode = ViewportDragMode.ToolDrag;
    }

    private void BeginRotateRingDrag(Ray3 ray, Point pressPoint, Matrix4x4 world)
    {
        dragStartAxis = AxisDirectionInWorld(activeGizmoAxis, world);
        (dragStartU, dragStartV) = RingBasis(activeGizmoAxis, world);

        double facing = Math.Abs(Vector3.Dot(viewModel!.EditorCamera.Forward, dragStartAxis));
        if (facing < EdgeOnRingDotThreshold)
        {
            dragUseScreenRotation = true;
            dragStartScreenTangent = ComputeScreenRingTangent(pressPoint);
            return;
        }

        dragStartRingAngle = RingAngleInBasis(
            ray, dragStartCenter, dragStartAxis, dragStartU, dragStartV);
        lastRingAngle = dragStartRingAngle;
    }

    private Vector ComputeScreenRingTangent(Point pressPoint)
    {
        Point? center2d = WorldToScreen(dragStartCenter);
        Point? axisEnd2d = WorldToScreen(dragStartCenter + (dragStartAxis * (float)dragStartAxisLength));
        if (center2d is null || axisEnd2d is null)
        {
            return new Vector(1.0, 0.0);
        }

        Vector axis2d = axisEnd2d.Value - center2d.Value;
        double len = Math.Sqrt((axis2d.X * axis2d.X) + (axis2d.Y * axis2d.Y));
        if (len < 1e-4)
        {
            return new Vector(1.0, 0.0);
        }

        Vector tangent = new(-axis2d.Y / len, axis2d.X / len);
        Vector fromCenter = pressPoint - center2d.Value;
        if ((fromCenter.X * axis2d.X) + (fromCenter.Y * axis2d.Y) < 0.0)
        {
            tangent = new Vector(-tangent.X, -tangent.Y);
        }

        return tangent;
    }

    private void ApplyToolDrag(Point point)
    {
        if (viewModel is null || dragSnapshots.Count == 0)
        {
            return;
        }

        Ray3 ray = viewModel.EditorCamera.ScreenPointToRay(
            point.X, point.Y, Bounds.Width, Bounds.Height);

        if (viewModel.IsMoveTool)
        {
            ApplyMoveToolDrag(ray);
        }
        else if (viewModel.IsRotateTool)
        {
            ApplyRotateToolDrag(ray, point);
        }
        else if (viewModel.IsScaleTool)
        {
            ApplyScaleToolDrag(ray, point);
        }
    }

    private void ApplyMoveToolDrag(Ray3 ray)
    {
        if (activeGizmoAxis >= 3 || activeGizmoAxis < 0)
        {
            double? hit = RayPlaneHit(ray, dragStartCenter, dragStartPlaneNormal);
            if (hit is not null)
            {
                Vector3 totalDelta = ray.At(hit.Value) - dragStartPlaneHit;
                viewModel!.ApplyMoveFromSnapshots(dragSnapshots, totalDelta);
            }

            return;
        }

        double parameter = ClosestParameterOnAxis(ray, dragStartCenter, dragStartAxis);
        double totalDistance = parameter - dragStartAxisParameter;
        viewModel!.ApplyMoveFromSnapshots(
            dragSnapshots,
            dragStartAxis * (float)totalDistance,
            dragStartAxis);
    }

    private void ApplyRotateToolDrag(Ray3 ray, Point point)
    {
        if (activeGizmoAxis < 0)
        {
            double totalDegrees = (point.X - dragStartPoint.X) * 0.5;
            viewModel!.ApplyRotateFromSnapshots(dragSnapshots, Vector3.UnitY, totalDegrees);
            return;
        }

        if (dragUseScreenRotation)
        {
            Vector totalScreen = point - dragStartPoint;
            double pixels = (totalScreen.X * dragStartScreenTangent.X)
                + (totalScreen.Y * dragStartScreenTangent.Y);
            double totalDegrees = pixels * 0.75;
            dragAccumulatedRingRadians = totalDegrees * RadiansPerDegree;
            viewModel!.ApplyRotateFromSnapshots(dragSnapshots, dragStartAxis, totalDegrees);
            return;
        }

        double angle = RingAngleInBasis(
            ray, dragStartCenter, dragStartAxis, dragStartU, dragStartV);
        if (!double.IsNaN(angle) && !double.IsNaN(lastRingAngle))
        {
            double step = angle - lastRingAngle;
            while (step > Math.PI)
            {
                step -= 2.0 * Math.PI;
            }

            while (step < -Math.PI)
            {
                step += 2.0 * Math.PI;
            }

            dragAccumulatedRingRadians += step;
            lastRingAngle = angle;
            viewModel!.ApplyRotateFromSnapshots(
                dragSnapshots,
                dragStartAxis,
                dragAccumulatedRingRadians * 180.0 / Math.PI);
        }
    }

    private void ApplyScaleToolDrag(Ray3 ray, Point point)
    {
        if (activeGizmoAxis == CenterBallHandle || activeGizmoAxis < 0)
        {
            double uniformFactor = Math.Max(
                0.05,
                1.0 + ((point.X - dragStartPoint.X) / GizmoAxisScreenLength));
            viewModel!.ApplyScaleFromSnapshots(dragSnapshots, -1, uniformFactor);
            return;
        }

        double parameter = ClosestParameterOnAxis(ray, dragStartCenter, dragStartAxis);
        double totalDelta = parameter - dragStartAxisParameter;
        double scaleFactor = Math.Max(
            0.05,
            1.0 + (totalDelta / Math.Max(dragStartAxisLength, 0.05)));
        viewModel!.ApplyScaleFromSnapshots(dragSnapshots, activeGizmoAxis, scaleFactor);
    }

    private Vector3 AxisDirectionInWorld(int axis, Matrix4x4 world)
    {
        Vector3[] axes = { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ };
        if (viewModel is not null && viewModel.UseWorldSpace && !viewModel.IsScaleTool)
        {
            return axes[axis];
        }

        return Vector3.Normalize(Vector3.TransformNormal(axes[axis], world));
    }

    private Vector3 PlaneDragNormal(int handle, Matrix4x4 world)
    {
        if (handle == CenterBallHandle)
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

    private static double RingAngleInBasis(
        Ray3 ray,
        Vector3 center,
        Vector3 normal,
        Vector3 u,
        Vector3 v)
    {
        double? hit = RayPlaneHit(ray, center, normal);
        if (hit is null)
        {
            return double.NaN;
        }

        Vector3 onPlane = ray.At(hit.Value) - center;
        return Math.Atan2(Vector3.Dot(onPlane, v), Vector3.Dot(onPlane, u));
    }
}
