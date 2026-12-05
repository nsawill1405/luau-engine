using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using NumericsVector3 = System.Numerics.Vector3;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Editor.Views;

// draws the move, rotate and scale gizmos over the viewport as plain shapes and hit-tests
// them in screen space. the center of the gizmo is the selected object's world position and
// the axes follow its rotation, so a rotated object's handles point the way it faces
public partial class ViewportPanel
{
    private const double GizmoHitDistancePixels = 9.0;
    private const double GizmoAxisScreenLength = 72.0;
    private const double GizmoRingScreenRadius = 56.0;
    private const int GizmoRingSegments = 48;

    private static readonly IBrush AxisXBrush = new SolidColorBrush(Color.Parse("#F85149"));
    private static readonly IBrush AxisYBrush = new SolidColorBrush(Color.Parse("#56D364"));
    private static readonly IBrush AxisZBrush = new SolidColorBrush(Color.Parse("#58A6FF"));

    private readonly Line[] axisLines = new Line[3];
    private readonly Ellipse[] axisCaps = new Ellipse[3];
    private readonly Polyline[] axisRings = new Polyline[3];
    private bool gizmoShapesReady;
    private int activeGizmoAxis = -1;

    private static readonly NumericsVector3[] AxisDirections =
    {
        NumericsVector3.UnitX,
        NumericsVector3.UnitY,
        NumericsVector3.UnitZ,
    };

    private void InitialiseGizmos()
    {
        for (int axis = 0; axis < 3; axis += 1)
        {
            axisLines[axis] = new Line { StrokeThickness = 2.5, IsHitTestVisible = false };
            axisCaps[axis] = new Ellipse { Width = 9, Height = 9, IsHitTestVisible = false };
            axisRings[axis] = new Polyline { StrokeThickness = 2, IsHitTestVisible = false };
            GizmoOverlay.Children.Add(axisRings[axis]);
            GizmoOverlay.Children.Add(axisLines[axis]);
            GizmoOverlay.Children.Add(axisCaps[axis]);
        }

        gizmoShapesReady = true;
    }

    // projects a world point into viewport pixels; null when behind the camera
    private Point? WorldToScreen(NumericsVector3 world)
    {
        if (viewModel is null || Bounds.Width <= 0.0 || Bounds.Height <= 0.0)
        {
            return null;
        }

        float aspectRatio = (float)(Bounds.Width / Bounds.Height);
        RenderCamera camera = viewModel.EditorCamera.ToRenderCamera(
            aspectRatio, SceneRenderExtractor.DefaultNearClip, SceneRenderExtractor.DefaultFarClip);
        Matrix4x4 viewProjection = camera.View * camera.Projection;
        Vector4 clip = Vector4.Transform(new Vector4(world, 1.0f), viewProjection);
        if (clip.W <= 0.001f)
        {
            return null;
        }

        double ndcX = clip.X / clip.W;
        double ndcY = clip.Y / clip.W;
        return new Point((ndcX + 1.0) * 0.5 * Bounds.Width, (1.0 - ndcY) * 0.5 * Bounds.Height);
    }

    private void UpdateGizmos()
    {
        if (!gizmoShapesReady)
        {
            return;
        }

        bool visible = viewModel is not null
            && viewModel.CanEditScene
            && !viewModel.IsPlaying
            && viewModel.SelectedNode is { IsSceneRoot: false }
            && !viewModel.IsSelectTool;
        if (!visible)
        {
            HideGizmos();
            return;
        }

        SceneObject sceneObject = viewModel!.SelectedNode!.RequireSceneObject();
        Matrix4x4 world = SceneFraming.WorldMatrix(viewModel.Document, sceneObject);
        NumericsVector3 center = world.Translation;
        Point? centerScreen = WorldToScreen(center);
        if (centerScreen is null)
        {
            HideGizmos();
            return;
        }

        if (viewModel.IsRotateTool)
        {
            DrawRotationRings(center, centerScreen.Value, world);
        }
        else
        {
            DrawAxisHandles(center, centerScreen.Value, world);
        }
    }

    private void HideGizmos()
    {
        for (int axis = 0; axis < 3; axis += 1)
        {
            axisLines[axis].IsVisible = false;
            axisCaps[axis].IsVisible = false;
            axisRings[axis].IsVisible = false;
        }
    }

    // the world length that projects to a fixed pixel size at the object's depth
    private double WorldLengthForPixels(NumericsVector3 center, double pixels)
    {
        double distance = (center - viewModel!.EditorCamera.Position).Length();
        double halfFov = EditorCamera.FieldOfViewDegrees * 0.5 * Math.PI / 180.0;
        double worldPerPixel = 2.0 * distance * Math.Tan(halfFov) / Math.Max(Bounds.Height, 1.0);
        return worldPerPixel * pixels;
    }

    private void DrawAxisHandles(NumericsVector3 center, Point centerScreen, Matrix4x4 world)
    {
        double axisLength = WorldLengthForPixels(center, GizmoAxisScreenLength);
        bool isScale = viewModel!.IsScaleTool;
        for (int axis = 0; axis < 3; axis += 1)
        {
            NumericsVector3 direction = NumericsVector3.TransformNormal(AxisDirections[axis], world);
            direction = NumericsVector3.Normalize(direction);
            Point? endScreen = WorldToScreen(center + direction * (float)axisLength);
            axisRings[axis].IsVisible = false;
            if (endScreen is null)
            {
                axisLines[axis].IsVisible = false;
                axisCaps[axis].IsVisible = false;
                continue;
            }

            IBrush brush = BrushForAxis(axis);
            axisLines[axis].StartPoint = centerScreen;
            axisLines[axis].EndPoint = endScreen.Value;
            axisLines[axis].Stroke = brush;
            axisLines[axis].IsVisible = true;
            axisCaps[axis].Fill = brush;
            if (isScale)
            {
                // scale handles are square caps
                axisCaps[axis].Width = 9;
                axisCaps[axis].Height = 9;
                axisCaps[axis].RenderTransform = new RotateTransform(45.0);
            }
            else
            {
                axisCaps[axis].RenderTransform = null;
            }

            Canvas.SetLeft(axisCaps[axis], endScreen.Value.X - axisCaps[axis].Width / 2.0);
            Canvas.SetTop(axisCaps[axis], endScreen.Value.Y - axisCaps[axis].Height / 2.0);
            axisCaps[axis].IsVisible = true;
        }
    }

    private void DrawRotationRings(NumericsVector3 center, Point centerScreen, Matrix4x4 world)
    {
        double radius = WorldLengthForPixels(center, GizmoRingScreenRadius);
        for (int axis = 0; axis < 3; axis += 1)
        {
            axisLines[axis].IsVisible = false;
            axisCaps[axis].IsVisible = false;
            (NumericsVector3 u, NumericsVector3 v) = RingBasis(axis, world);
            var points = new Avalonia.Points();
            bool anyVisible = false;
            for (int segment = 0; segment <= GizmoRingSegments; segment += 1)
            {
                double angle = segment * 2.0 * Math.PI / GizmoRingSegments;
                NumericsVector3 offset = (u * (float)Math.Cos(angle) + v * (float)Math.Sin(angle)) * (float)radius;
                Point? screen = WorldToScreen(center + offset);
                if (screen is null)
                {
                    continue;
                }

                points.Add(screen.Value);
                anyVisible = true;
            }

            axisRings[axis].Points = points;
            axisRings[axis].Stroke = BrushForAxis(axis);
            axisRings[axis].IsVisible = anyVisible && points.Count > 8;
        }
    }

    // the two axes perpendicular to the ring's own axis, rotated with the object
    private static (NumericsVector3 U, NumericsVector3 V) RingBasis(int axis, Matrix4x4 world)
    {
        NumericsVector3 u = NumericsVector3.TransformNormal(AxisDirections[(axis + 1) % 3], world);
        NumericsVector3 v = NumericsVector3.TransformNormal(AxisDirections[(axis + 2) % 3], world);
        return (NumericsVector3.Normalize(u), NumericsVector3.Normalize(v));
    }

    private static IBrush BrushForAxis(int axis)
    {
        return axis switch
        {
            0 => AxisXBrush,
            1 => AxisYBrush,
            _ => AxisZBrush,
        };
    }

    // which gizmo handle is under the cursor, or -1; checked before any object picking
    private int HitTestGizmo(Point point)
    {
        if (viewModel is null || viewModel.SelectedNode is null || viewModel.SelectedNode.IsSceneRoot)
        {
            return -1;
        }

        SceneObject sceneObject = viewModel.SelectedNode.RequireSceneObject();
        Matrix4x4 world = SceneFraming.WorldMatrix(viewModel.Document, sceneObject);
        NumericsVector3 center = world.Translation;
        Point? centerScreen = WorldToScreen(center);
        if (centerScreen is null)
        {
            return -1;
        }

        if (viewModel.IsRotateTool)
        {
            return HitTestRings(point, center, centerScreen.Value, world);
        }

        return HitTestAxisLines(point, center, centerScreen.Value, world);
    }

    private int HitTestAxisLines(Point point, NumericsVector3 center, Point centerScreen, Matrix4x4 world)
    {
        double axisLength = WorldLengthForPixels(center, GizmoAxisScreenLength);
        for (int axis = 0; axis < 3; axis += 1)
        {
            NumericsVector3 direction = NumericsVector3.Normalize(NumericsVector3.TransformNormal(AxisDirections[axis], world));
            Point? endScreen = WorldToScreen(center + direction * (float)axisLength);
            if (endScreen is null)
            {
                continue;
            }

            if (DistanceToSegment(point, centerScreen, endScreen.Value) <= GizmoHitDistancePixels)
            {
                return axis;
            }
        }

        return -1;
    }

    private int HitTestRings(Point point, NumericsVector3 center, Point centerScreen, Matrix4x4 world)
    {
        double radius = WorldLengthForPixels(center, GizmoRingScreenRadius);
        for (int axis = 0; axis < 3; axis += 1)
        {
            (NumericsVector3 u, NumericsVector3 v) = RingBasis(axis, world);
            double bestDistance = double.MaxValue;
            for (int segment = 0; segment < GizmoRingSegments; segment += 1)
            {
                double angle = segment * 2.0 * Math.PI / GizmoRingSegments;
                NumericsVector3 offset = (u * (float)Math.Cos(angle) + v * (float)Math.Sin(angle)) * (float)radius;
                Point? screen = WorldToScreen(center + offset);
                if (screen is null)
                {
                    continue;
                }

                Vector ringDelta = screen.Value - point;
                bestDistance = Math.Min(bestDistance, Math.Sqrt(ringDelta.X * ringDelta.X + ringDelta.Y * ringDelta.Y));
            }

            if (bestDistance <= GizmoHitDistancePixels)
            {
                return axis;
            }
        }

        return -1;
    }

    private static double DistanceToSegment(Point point, Point start, Point end)
    {
        Vector segment = end - start;
        double lengthSquared = segment.X * segment.X + segment.Y * segment.Y;
        if (lengthSquared < 1e-9)
        {
            Vector zero = point - start;
            return Math.Sqrt(zero.X * zero.X + zero.Y * zero.Y);
        }

        double t = ((point.X - start.X) * segment.X + (point.Y - start.Y) * segment.Y) / lengthSquared;
        t = Math.Clamp(t, 0.0, 1.0);
        Point closest = start + segment * t;
        Vector delta = point - closest;
        return Math.Sqrt(delta.X * delta.X + delta.Y * delta.Y);
    }
}
