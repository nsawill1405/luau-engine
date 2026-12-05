using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using NumericsVector3 = System.Numerics.Vector3;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Editor.Views;

// draws the selection highlight and the move, rotate and scale gizmos over the viewport as
// plain shapes, and hit-tests them in screen space. axes follow the object's rotation, arrow
// heads mark move handles, rings mark rotation, square caps mark scale
public partial class ViewportPanel
{
    private const double GizmoHitDistancePixels = 10.0;
    private const double GizmoAxisScreenLength = 80.0;
    private const double GizmoRingScreenRadius = 60.0;
    private const int GizmoRingSegments = 48;

    private static readonly IBrush AxisXBrush = new SolidColorBrush(Color.Parse("#F85149"));
    private static readonly IBrush AxisYBrush = new SolidColorBrush(Color.Parse("#56D364"));
    private static readonly IBrush AxisZBrush = new SolidColorBrush(Color.Parse("#58A6FF"));
    private static readonly IBrush SelectionBrush = new SolidColorBrush(Color.Parse("#3FA7FF"));
    private static readonly IBrush AxisXDimBrush = new SolidColorBrush(Color.Parse("#66F85149"));
    private static readonly IBrush AxisYDimBrush = new SolidColorBrush(Color.Parse("#6656D364"));
    private static readonly IBrush AxisZDimBrush = new SolidColorBrush(Color.Parse("#6658A6FF"));

    private readonly Line[] axisLines = new Line[3];
    private readonly Polygon[] axisArrowheads = new Polygon[3];
    private readonly Ellipse[] axisCaps = new Ellipse[3];
    private readonly Polyline[] axisRings = new Polyline[3];
    private readonly Line[] selectionEdges = new Line[12];
    private readonly Polygon[] planeHandles = new Polygon[3];
    private Ellipse? centerBall;
    private bool gizmoShapesReady;

    // gizmo handles: 0-2 are the axes, 3-5 are the move planes whose normals are axes 0-2,
    // 6 is the center ball for camera-plane free moves
    private int activeGizmoAxis = -1;
    private const int CenterBallHandle = 6;

    private static readonly NumericsVector3[] AxisDirections =
    {
        NumericsVector3.UnitX,
        NumericsVector3.UnitY,
        NumericsVector3.UnitZ,
    };

    // the 12 edges of a unit cube as pairs of corner indices into (±0.5, ±0.5, ±0.5)
    private static readonly (int A, int B)[] CubeEdges =
    {
        (0, 1), (2, 3), (4, 5), (6, 7),
        (0, 2), (1, 3), (4, 6), (5, 7),
        (0, 4), (1, 5), (2, 6), (3, 7),
    };

    private void InitialiseGizmos()
    {
        for (int axis = 0; axis < 3; axis += 1)
        {
            axisRings[axis] = new Polyline { StrokeThickness = 2, IsHitTestVisible = false };
            axisLines[axis] = new Line { StrokeThickness = 3, IsHitTestVisible = false };
            axisArrowheads[axis] = new Polygon { IsHitTestVisible = false };
            axisCaps[axis] = new Ellipse { Width = 9, Height = 9, IsHitTestVisible = false };
            GizmoOverlay.Children.Add(axisRings[axis]);
            GizmoOverlay.Children.Add(axisLines[axis]);
            GizmoOverlay.Children.Add(axisArrowheads[axis]);
            GizmoOverlay.Children.Add(axisCaps[axis]);
        }

        for (int plane = 0; plane < 3; plane += 1)
        {
            planeHandles[plane] = new Polygon { IsHitTestVisible = false, Opacity = 0.75 };
            GizmoOverlay.Children.Add(planeHandles[plane]);
        }

        centerBall = new Ellipse
        {
            Width = 11,
            Height = 11,
            Fill = new SolidColorBrush(Color.Parse("#CCFFFFFF")),
            IsHitTestVisible = false,
        };
        GizmoOverlay.Children.Add(centerBall);

        for (int edge = 0; edge < selectionEdges.Length; edge += 1)
        {
            selectionEdges[edge] = new Line
            {
                Stroke = SelectionBrush,
                StrokeThickness = 1.5,
                IsHitTestVisible = false,
                IsVisible = false,
            };
            GizmoOverlay.Children.Insert(edge, selectionEdges[edge]);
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

        bool hasSelection = viewModel is not null
            && viewModel.CanEditScene
            && !viewModel.IsPlaying
            && viewModel.SelectedNode is { IsSceneRoot: false };
        if (!hasSelection)
        {
            HideGizmos();
            return;
        }

        foreach (LuauEngine.Editor.Core.Models.SceneNode extra in viewModel!.AdditionalSelection)
        {
            SceneObject extraObject = extra.RequireSceneObject();
            DrawSelectionBox(SceneFraming.WorldMatrix(viewModel.Document, extraObject));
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

        DrawSelectionBox(world);
        if (viewModel.IsSelectTool)
        {
            HideToolHandles();
            return;
        }

        if (viewModel.IsRotateTool)
        {
            DrawRotationRings(center, world);
            foreach (Polygon plane in planeHandles)
            {
                plane.IsVisible = false;
            }

            if (centerBall is not null)
            {
                centerBall.IsVisible = false;
            }
        }
        else
        {
            DrawAxisHandles(center, centerScreen.Value, world);
            DrawPlaneHandles(center, world);
        }
    }

    // a blue wireframe box around the selection, like studio's selection highlight
    private void DrawSelectionBox(Matrix4x4 world)
    {
        Span<NumericsVector3> corners = stackalloc NumericsVector3[8];
        for (int corner = 0; corner < 8; corner += 1)
        {
            float x = (corner & 1) == 0 ? -0.5f : 0.5f;
            float y = (corner & 2) == 0 ? -0.5f : 0.5f;
            float z = (corner & 4) == 0 ? -0.5f : 0.5f;
            corners[corner] = NumericsVector3.Transform(new NumericsVector3(x, y, z), world);
        }

        for (int edge = 0; edge < CubeEdges.Length; edge += 1)
        {
            Point? start = WorldToScreen(corners[CubeEdges[edge].A]);
            Point? end = WorldToScreen(corners[CubeEdges[edge].B]);
            if (start is null || end is null)
            {
                selectionEdges[edge].IsVisible = false;
                continue;
            }

            selectionEdges[edge].StartPoint = start.Value;
            selectionEdges[edge].EndPoint = end.Value;
            selectionEdges[edge].IsVisible = true;
        }
    }

    private void HideGizmos()
    {
        HideToolHandles();
        foreach (Line edge in selectionEdges)
        {
            edge.IsVisible = false;
        }
    }

    private void HideToolHandles()
    {
        for (int axis = 0; axis < 3; axis += 1)
        {
            axisLines[axis].IsVisible = false;
            axisCaps[axis].IsVisible = false;
            axisRings[axis].IsVisible = false;
            axisArrowheads[axis].IsVisible = false;
            planeHandles[axis].IsVisible = false;
        }

        if (centerBall is not null)
        {
            centerBall.IsVisible = false;
        }
    }

    // the world length that projects to a fixed pixel size at the object's depth
    private double WorldLengthForPixels(NumericsVector3 center, double pixels)
    {
        double distance = Math.Max((center - viewModel!.EditorCamera.Position).Length(), 0.1);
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
            axisRings[axis].IsVisible = false;
            NumericsVector3 direction = NumericsVector3.Normalize(NumericsVector3.TransformNormal(AxisDirections[axis], world));
            Point? endScreen = WorldToScreen(center + direction * (float)axisLength);
            if (endScreen is null)
            {
                axisLines[axis].IsVisible = false;
                axisCaps[axis].IsVisible = false;
                axisArrowheads[axis].IsVisible = false;
                continue;
            }

            IBrush brush = BrushForAxis(axis);
            axisLines[axis].StartPoint = centerScreen;
            axisLines[axis].EndPoint = endScreen.Value;
            axisLines[axis].Stroke = brush;
            axisLines[axis].IsVisible = true;

            if (isScale)
            {
                axisArrowheads[axis].IsVisible = false;
                axisCaps[axis].Fill = brush;
                axisCaps[axis].Width = 9;
                axisCaps[axis].Height = 9;
                axisCaps[axis].RenderTransform = new RotateTransform(45.0);
                Canvas.SetLeft(axisCaps[axis], endScreen.Value.X - 4.5);
                Canvas.SetTop(axisCaps[axis], endScreen.Value.Y - 4.5);
                axisCaps[axis].IsVisible = true;
            }
            else
            {
                axisCaps[axis].IsVisible = false;
                DrawArrowhead(axis, centerScreen, endScreen.Value, brush);
            }
        }
    }

    // a small triangle at the line end, rotated to point along the line
    private void DrawArrowhead(int axis, Point centerScreen, Point endScreen, IBrush brush)
    {
        Vector along = endScreen - centerScreen;
        double length = Math.Sqrt(along.X * along.X + along.Y * along.Y);
        if (length < 12.0)
        {
            axisArrowheads[axis].IsVisible = false;
            return;
        }

        Vector unit = new(along.X / length, along.Y / length);
        Vector perpendicular = new(-unit.Y, unit.X);
        const double arrowLength = 11.0;
        const double arrowWidth = 4.5;
        Point tip = endScreen;
        Point baseCenter = endScreen - unit * arrowLength;
        axisArrowheads[axis].Points = new Avalonia.Points
        {
            tip,
            baseCenter + perpendicular * arrowWidth,
            baseCenter - perpendicular * arrowWidth,
        };
        axisArrowheads[axis].Fill = brush;
        axisArrowheads[axis].IsVisible = true;
    }

    // small squares in the planes between axes plus the centre ball, move tool only
    private void DrawPlaneHandles(NumericsVector3 center, Matrix4x4 world)
    {
        bool isMove = viewModel!.IsMoveTool;
        double axisLength = WorldLengthForPixels(center, GizmoAxisScreenLength);
        double planeOffset = axisLength * 0.38;
        NumericsVector3[] worldAxes = new NumericsVector3[3];
        for (int axis = 0; axis < 3; axis += 1)
        {
            worldAxes[axis] = NumericsVector3.Normalize(NumericsVector3.TransformNormal(AxisDirections[axis], world));
        }

        for (int normal = 0; normal < 3; normal += 1)
        {
            int axisA = (normal + 1) % 3;
            int axisB = (normal + 2) % 3;
            if (!isMove)
            {
                planeHandles[normal].IsVisible = false;
                continue;
            }

            NumericsVector3 squareCenter = center + (worldAxes[axisA] + worldAxes[axisB]) * (float)planeOffset;
            Point? center2d = WorldToScreen(squareCenter);
            Point? edge1 = WorldToScreen(squareCenter + worldAxes[axisA] * (float)(axisLength * 0.22));
            Point? edge2 = WorldToScreen(squareCenter + worldAxes[axisB] * (float)(axisLength * 0.22));
            if (center2d is null || edge1 is null || edge2 is null)
            {
                planeHandles[normal].IsVisible = false;
                continue;
            }

            Vector along1 = edge1.Value - center2d.Value;
            Vector along2 = edge2.Value - center2d.Value;
            planeHandles[normal].Points = new Avalonia.Points
            {
                center2d.Value,
                center2d.Value + along1,
                center2d.Value + along1 + along2,
                center2d.Value + along2,
            };
            planeHandles[normal].Fill = DimBrushForAxis(normal);
            planeHandles[normal].Stroke = BrushForAxis(normal);
            planeHandles[normal].StrokeThickness = 1;
            planeHandles[normal].IsVisible = true;
        }

        Point? ballCenter = WorldToScreen(center);
        if (isMove && ballCenter is not null && centerBall is not null)
        {
            Canvas.SetLeft(centerBall, ballCenter.Value.X - 5.5);
            Canvas.SetTop(centerBall, ballCenter.Value.Y - 5.5);
            centerBall.IsVisible = true;
        }
        else if (centerBall is not null)
        {
            centerBall.IsVisible = false;
        }
    }

    private void DrawRotationRings(NumericsVector3 center, Matrix4x4 world)
    {
        double radius = WorldLengthForPixels(center, GizmoRingScreenRadius);
        for (int axis = 0; axis < 3; axis += 1)
        {
            axisLines[axis].IsVisible = false;
            axisCaps[axis].IsVisible = false;
            axisArrowheads[axis].IsVisible = false;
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

    private static IBrush DimBrushForAxis(int axis)
    {
        return axis switch
        {
            0 => AxisXDimBrush,
            1 => AxisYDimBrush,
            _ => AxisZDimBrush,
        };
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
        if (viewModel is null || viewModel.IsSelectTool
            || viewModel.SelectedNode is null || viewModel.SelectedNode.IsSceneRoot)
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
            return HitTestRings(point, center, world);
        }

        if (viewModel.IsMoveTool)
        {
            // the centre ball and plane squares win over the axis lines
            Vector ballDelta = point - centerScreen.Value;
            if (Math.Sqrt(ballDelta.X * ballDelta.X + ballDelta.Y * ballDelta.Y) <= 8.0)
            {
                return CenterBallHandle;
            }

            double axisLength = WorldLengthForPixels(center, GizmoAxisScreenLength);
            double planeOffset = axisLength * 0.38;
            for (int normal = 0; normal < 3; normal += 1)
            {
                NumericsVector3 directionA = NumericsVector3.Normalize(NumericsVector3.TransformNormal(AxisDirections[(normal + 1) % 3], world));
                NumericsVector3 directionB = NumericsVector3.Normalize(NumericsVector3.TransformNormal(AxisDirections[(normal + 2) % 3], world));
                NumericsVector3 squareCenter = center + (directionA + directionB) * (float)planeOffset;
                Point? square2d = WorldToScreen(squareCenter);
                if (square2d is null)
                {
                    continue;
                }

                // the squares are bigger now, so the hit disc is wider than the axis lines'
                Vector squareDelta = point - square2d.Value;
                if (Math.Sqrt(squareDelta.X * squareDelta.X + squareDelta.Y * squareDelta.Y) <= 17.0)
                {
                    return 3 + normal;
                }
            }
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

    private int HitTestRings(Point point, NumericsVector3 center, Matrix4x4 world)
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

    // the parameter along an axis line closest to a picking ray, so axis drags feel 1:1
    // in 3d no matter which way the camera faces; standard closest-point-between-lines maths
    private static double ClosestParameterOnAxis(Ray3 ray, NumericsVector3 axisOrigin, NumericsVector3 axisDirection)
    {
        NumericsVector3 rayOrigin = ray.Origin;
        NumericsVector3 rayDirection = ray.Direction;
        NumericsVector3 offset = rayOrigin - axisOrigin;
        float axisDotRay = NumericsVector3.Dot(axisDirection, rayDirection);
        float axisDotOffset = NumericsVector3.Dot(axisDirection, offset);
        float rayDotOffset = NumericsVector3.Dot(rayDirection, offset);
        float denominator = 1.0f - axisDotRay * axisDotRay;
        if (Math.Abs(denominator) < 1e-6f)
        {
            // ray parallel to the axis: fall back to projecting the ray origin
            return axisDotOffset;
        }

        return (axisDotOffset - axisDotRay * rayDotOffset) / denominator;
    }
}
