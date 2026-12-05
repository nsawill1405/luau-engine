using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Views;

// draws selection wireframes and Move / Rotate / Scale gizmos over the viewport,
// with depth-cued rotation rings, real scale cubes, and hover/active highlights.
// projection and hit-testing live in ViewportPanel.GizmoHitTest.cs.
public partial class ViewportPanel
{
    private const double GizmoHitDistancePixels = 12.0;
    private const double GizmoAxisScreenLength = 84.0;
    private const double GizmoRingScreenRadius = 64.0;
    private const double GizmoPlaneOffsetRatio = 0.24;
    private const double GizmoPlaneSizeRatio = 0.20;
    private const int GizmoRingSegments = 56;
    private const int CenterBallHandle = 6;

    private static readonly IBrush AxisXBrush = new SolidColorBrush(Color.Parse("#F25C54"));
    private static readonly IBrush AxisYBrush = new SolidColorBrush(Color.Parse("#2ECC71"));
    private static readonly IBrush AxisZBrush = new SolidColorBrush(Color.Parse("#38A3FF"));
    private static readonly IBrush HandleHighlightBrush = new SolidColorBrush(Color.Parse("#FFE066"));
    private static readonly IBrush HandleOutlineBrush = new SolidColorBrush(Color.Parse("#CC12141A"));
    private static readonly IBrush SelectionBrush = new SolidColorBrush(Color.Parse("#38A3FF"));
    private static readonly IBrush AxisXDimBrush = new SolidColorBrush(Color.Parse("#55F25C54"));
    private static readonly IBrush AxisYDimBrush = new SolidColorBrush(Color.Parse("#552ECC71"));
    private static readonly IBrush AxisZDimBrush = new SolidColorBrush(Color.Parse("#5538A3FF"));
    private static readonly IBrush PlaneHighlightBrush = new SolidColorBrush(Color.Parse("#88FFE066"));
    private static readonly IBrush RotateBackdropBrush = new SolidColorBrush(Color.Parse("#2010131A"));
    private static readonly IBrush RotateRimBrush = new SolidColorBrush(Color.Parse("#44FFFFFF"));

    private readonly Line[] axisLines = new Line[3];
    private readonly Polygon[] axisArrowheads = new Polygon[3];
    private readonly Rectangle[] axisScaleCubes = new Rectangle[3];
    private readonly Polyline[] axisRingsBack = new Polyline[3];
    private readonly Polyline[] axisRingsFront = new Polyline[3];
    private readonly Polygon[] planeHandles = new Polygon[3];
    private readonly List<Line> selectionEdgePool = new();
    private Ellipse? rotateBackdrop;
    private Line? rotateStartGuide;
    private Line? rotateCurrentGuide;
    private Ellipse? centerMoveBall;
    private Rectangle? centerScaleCube;
    private bool gizmoShapesReady;

    // 0-2 = X/Y/Z axes, 3-5 = move planes perpendicular to X/Y/Z, 6 = center free-move / uniform-scale
    private int activeGizmoAxis = -1;
    private int hoveredGizmoAxis = -1;

    private static readonly NumericsVector3[] AxisDirections =
    {
        NumericsVector3.UnitX,
        NumericsVector3.UnitY,
        NumericsVector3.UnitZ,
    };

    private static readonly (int A, int B)[] CubeEdges =
    {
        (0, 1), (2, 3), (4, 5), (6, 7),
        (0, 2), (1, 3), (4, 6), (5, 7),
        (0, 4), (1, 5), (2, 6), (3, 7),
    };

    private int HighlightedHandle => activeGizmoAxis >= 0 ? activeGizmoAxis : hoveredGizmoAxis;

    private void InitialiseGizmos()
    {
        rotateBackdrop = new Ellipse
        {
            Fill = RotateBackdropBrush,
            Stroke = RotateRimBrush,
            StrokeThickness = 1.0,
            IsHitTestVisible = false,
            IsVisible = false,
        };
        GizmoOverlay.Children.Add(rotateBackdrop);

        for (int axis = 0; axis < 3; axis += 1)
        {
            axisRingsBack[axis] = new Polyline { StrokeThickness = 1.4, Opacity = 0.22, IsHitTestVisible = false };
            axisRingsFront[axis] = new Polyline
            {
                StrokeThickness = 2.8,
                StrokeLineCap = PenLineCap.Round,
                IsHitTestVisible = false,
            };
            GizmoOverlay.Children.Add(axisRingsBack[axis]);
            GizmoOverlay.Children.Add(axisRingsFront[axis]);
        }

        rotateStartGuide = new Line
        {
            Stroke = RotateRimBrush,
            StrokeThickness = 1.4,
            IsHitTestVisible = false,
            IsVisible = false,
        };
        rotateCurrentGuide = new Line
        {
            Stroke = HandleHighlightBrush,
            StrokeThickness = 2.0,
            IsHitTestVisible = false,
            IsVisible = false,
        };
        GizmoOverlay.Children.Add(rotateStartGuide);
        GizmoOverlay.Children.Add(rotateCurrentGuide);

        for (int plane = 0; plane < 3; plane += 1)
        {
            planeHandles[plane] = new Polygon { IsHitTestVisible = false };
            GizmoOverlay.Children.Add(planeHandles[plane]);
        }

        for (int axis = 0; axis < 3; axis += 1)
        {
            axisLines[axis] = new Line
            {
                StrokeThickness = 3.0,
                StrokeLineCap = PenLineCap.Round,
                IsHitTestVisible = false,
            };
            axisArrowheads[axis] = new Polygon
            {
                Stroke = HandleOutlineBrush,
                StrokeThickness = 1.0,
                IsHitTestVisible = false,
            };
            axisScaleCubes[axis] = new Rectangle
            {
                Width = 10,
                Height = 10,
                RadiusX = 2,
                RadiusY = 2,
                Stroke = HandleOutlineBrush,
                StrokeThickness = 1.2,
                IsHitTestVisible = false,
            };
            GizmoOverlay.Children.Add(axisLines[axis]);
            GizmoOverlay.Children.Add(axisArrowheads[axis]);
            GizmoOverlay.Children.Add(axisScaleCubes[axis]);
        }

        centerMoveBall = new Ellipse
        {
            Width = 12,
            Height = 12,
            Fill = Brushes.White,
            Stroke = HandleOutlineBrush,
            StrokeThickness = 1.6,
            IsHitTestVisible = false,
        };
        centerScaleCube = new Rectangle
        {
            Width = 11,
            Height = 11,
            RadiusX = 2,
            RadiusY = 2,
            Fill = Brushes.White,
            Stroke = HandleOutlineBrush,
            StrokeThickness = 1.5,
            IsHitTestVisible = false,
        };
        GizmoOverlay.Children.Add(centerMoveBall);
        GizmoOverlay.Children.Add(centerScaleCube);
        gizmoShapesReady = true;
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

        int edgeCursor = 0;
        foreach (SceneNode extra in viewModel!.AdditionalSelection)
        {
            SceneObject extraObject = extra.RequireSceneObject();
            edgeCursor = DrawSelectionBox(SceneFraming.WorldMatrix(viewModel.Document, extraObject), edgeCursor);
        }

        SceneObject sceneObject = viewModel.SelectedNode!.RequireSceneObject();
        bool isGuiOnly = (sceneObject.GetComponent<ScreenGuiComponent>() is not null
            || sceneObject.GetComponent<GuiElementComponent>() is not null)
            && sceneObject.GetComponent<MeshRendererComponent>() is null
            && sceneObject.GetComponent<SpriteRendererComponent>() is null;
        if (isGuiOnly)
        {
            HideGizmos();
            return;
        }

        Matrix4x4 world = SceneFraming.WorldMatrix(viewModel.Document, sceneObject);
        edgeCursor = DrawSelectionBox(world, edgeCursor);
        HideUnusedSelectionEdges(edgeCursor);

        NumericsVector3 center = world.Translation;
        Point? centerScreen = WorldToScreen(center);
        if (centerScreen is null || viewModel.IsSelectTool)
        {
            HideToolHandles();
            return;
        }

        if (viewModel.IsRotateTool)
        {
            DrawRotationRings(center, centerScreen.Value, world);
        }
        else
        {
            HideRotationShapes();
            DrawAxisHandles(center, centerScreen.Value, world);
            DrawPlaneAndCenterHandles(center, centerScreen.Value, world);
        }
    }

    private int DrawSelectionBox(Matrix4x4 world, int startEdgeIndex)
    {
        EnsureSelectionEdgeCapacity(startEdgeIndex + CubeEdges.Length);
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
            Line line = selectionEdgePool[startEdgeIndex + edge];
            Point? start = WorldToScreen(corners[CubeEdges[edge].A]);
            Point? end = WorldToScreen(corners[CubeEdges[edge].B]);
            if (start is null || end is null)
            {
                line.IsVisible = false;
                continue;
            }

            line.StartPoint = start.Value;
            line.EndPoint = end.Value;
            line.IsVisible = true;
        }

        return startEdgeIndex + CubeEdges.Length;
    }

    private void EnsureSelectionEdgeCapacity(int required)
    {
        while (selectionEdgePool.Count < required)
        {
            Line line = new()
            {
                Stroke = SelectionBrush,
                StrokeThickness = 1.5,
                IsHitTestVisible = false,
                IsVisible = false,
            };
            GizmoOverlay.Children.Insert(selectionEdgePool.Count, line);
            selectionEdgePool.Add(line);
        }
    }

    private void HideUnusedSelectionEdges(int fromIndex)
    {
        for (int index = fromIndex; index < selectionEdgePool.Count; index += 1)
        {
            selectionEdgePool[index].IsVisible = false;
        }
    }

    private void HideGizmos()
    {
        HideToolHandles();
        HideUnusedSelectionEdges(0);
    }

    private void HideToolHandles()
    {
        HideRotationShapes();
        for (int axis = 0; axis < 3; axis += 1)
        {
            axisLines[axis].IsVisible = false;
            axisScaleCubes[axis].IsVisible = false;
            axisArrowheads[axis].IsVisible = false;
            planeHandles[axis].IsVisible = false;
        }

        if (centerMoveBall is not null)
        {
            centerMoveBall.IsVisible = false;
        }

        if (centerScaleCube is not null)
        {
            centerScaleCube.IsVisible = false;
        }
    }

    private void DrawAxisHandles(NumericsVector3 center, Point centerScreen, Matrix4x4 world)
    {
        double axisLength = WorldLengthForPixels(center, GizmoAxisScreenLength);
        bool isScale = viewModel!.IsScaleTool;
        bool isDragging = dragMode == ViewportDragMode.ToolDrag && activeGizmoAxis >= 0;

        for (int axis = 0; axis < 3; axis += 1)
        {
            NumericsVector3 direction = AxisDirectionInWorld(axis, world);
            Point? endScreen = WorldToScreen(center + (direction * (float)axisLength));
            if (endScreen is null)
            {
                axisLines[axis].IsVisible = false;
                axisScaleCubes[axis].IsVisible = false;
                axisArrowheads[axis].IsVisible = false;
                continue;
            }

            bool highlighted = HighlightedHandle == axis;
            IBrush brush = highlighted ? HandleHighlightBrush : BrushForAxis(axis);
            double opacity = isDragging && !highlighted ? 0.32 : 1.0;

            Vector along = endScreen.Value - centerScreen;
            double screenLen = Math.Sqrt((along.X * along.X) + (along.Y * along.Y));
            double tipTrim = isScale ? 5.0 : 12.0;
            Point shaftEnd = screenLen > tipTrim + 2.0
                ? endScreen.Value - (along * (tipTrim / screenLen))
                : endScreen.Value;

            axisLines[axis].StartPoint = centerScreen;
            axisLines[axis].EndPoint = shaftEnd;
            axisLines[axis].Stroke = brush;
            axisLines[axis].StrokeThickness = highlighted ? 4.2 : 3.0;
            axisLines[axis].Opacity = opacity;
            axisLines[axis].IsVisible = screenLen >= 8.0;

            if (isScale)
            {
                axisArrowheads[axis].IsVisible = false;
                double size = highlighted ? 12.0 : 10.0;
                axisScaleCubes[axis].Width = size;
                axisScaleCubes[axis].Height = size;
                axisScaleCubes[axis].Fill = brush;
                axisScaleCubes[axis].Opacity = opacity;
                Canvas.SetLeft(axisScaleCubes[axis], endScreen.Value.X - (size * 0.5));
                Canvas.SetTop(axisScaleCubes[axis], endScreen.Value.Y - (size * 0.5));
                axisScaleCubes[axis].IsVisible = screenLen >= 8.0;
            }
            else
            {
                axisScaleCubes[axis].IsVisible = false;
                DrawArrowhead(axis, centerScreen, endScreen.Value, brush, opacity, highlighted);
            }
        }
    }

    private void DrawArrowhead(
        int axis,
        Point centerScreen,
        Point endScreen,
        IBrush brush,
        double opacity,
        bool highlighted)
    {
        Vector along = endScreen - centerScreen;
        double length = Math.Sqrt((along.X * along.X) + (along.Y * along.Y));
        if (length < 14.0)
        {
            axisArrowheads[axis].IsVisible = false;
            return;
        }

        Vector unit = new(along.X / length, along.Y / length);
        Vector perpendicular = new(-unit.Y, unit.X);
        double arrowLength = highlighted ? 15.0 : 13.0;
        double arrowWidth = highlighted ? 6.2 : 5.2;
        Point baseCenter = endScreen - (unit * arrowLength);
        axisArrowheads[axis].Points = new Points
        {
            endScreen,
            baseCenter + (perpendicular * arrowWidth),
            baseCenter - (perpendicular * arrowWidth),
        };
        axisArrowheads[axis].Fill = brush;
        axisArrowheads[axis].Opacity = opacity;
        axisArrowheads[axis].IsVisible = true;
    }

    private void DrawPlaneAndCenterHandles(NumericsVector3 center, Point centerScreen, Matrix4x4 world)
    {
        bool isMove = viewModel!.IsMoveTool;
        bool isScale = viewModel.IsScaleTool;
        bool isDragging = dragMode == ViewportDragMode.ToolDrag && activeGizmoAxis >= 0;
        double axisLength = WorldLengthForPixels(center, GizmoAxisScreenLength);
        double planeOffset = axisLength * GizmoPlaneOffsetRatio;
        double planeSize = axisLength * GizmoPlaneSizeRatio;
        NumericsVector3 camForward = viewModel.EditorCamera.Forward;

        NumericsVector3[] worldAxes =
        {
            AxisDirectionInWorld(0, world),
            AxisDirectionInWorld(1, world),
            AxisDirectionInWorld(2, world),
        };

        for (int normal = 0; normal < 3; normal += 1)
        {
            if (!isMove || Math.Abs(NumericsVector3.Dot(camForward, worldAxes[normal])) < 0.18f)
            {
                planeHandles[normal].IsVisible = false;
                continue;
            }

            int axisA = (normal + 1) % 3;
            int axisB = (normal + 2) % 3;
            NumericsVector3 corner = center + ((worldAxes[axisA] + worldAxes[axisB]) * (float)planeOffset);
            Point? p0 = WorldToScreen(corner);
            Point? p1 = WorldToScreen(corner + (worldAxes[axisA] * (float)planeSize));
            Point? p2 = WorldToScreen(corner + ((worldAxes[axisA] + worldAxes[axisB]) * (float)planeSize));
            Point? p3 = WorldToScreen(corner + (worldAxes[axisB] * (float)planeSize));
            if (p0 is null || p1 is null || p2 is null || p3 is null)
            {
                planeHandles[normal].IsVisible = false;
                continue;
            }

            bool highlighted = HighlightedHandle == 3 + normal;
            planeHandles[normal].Points = new Points { p0.Value, p1.Value, p2.Value, p3.Value };
            planeHandles[normal].Fill = highlighted ? PlaneHighlightBrush : DimBrushForAxis(normal);
            planeHandles[normal].Stroke = highlighted ? HandleHighlightBrush : BrushForAxis(normal);
            planeHandles[normal].StrokeThickness = highlighted ? 1.8 : 1.1;
            planeHandles[normal].Opacity = isDragging && !highlighted ? 0.25 : 0.9;
            planeHandles[normal].IsVisible = true;
        }

        bool centerHighlighted = HighlightedHandle == CenterBallHandle;
        if (centerMoveBall is not null)
        {
            double size = centerHighlighted ? 14.0 : 12.0;
            centerMoveBall.Width = size;
            centerMoveBall.Height = size;
            centerMoveBall.Fill = centerHighlighted ? HandleHighlightBrush : Brushes.White;
            Canvas.SetLeft(centerMoveBall, centerScreen.X - (size * 0.5));
            Canvas.SetTop(centerMoveBall, centerScreen.Y - (size * 0.5));
            centerMoveBall.IsVisible = isMove;
        }

        if (centerScaleCube is not null)
        {
            double size = centerHighlighted ? 13.0 : 11.0;
            centerScaleCube.Width = size;
            centerScaleCube.Height = size;
            centerScaleCube.Fill = centerHighlighted ? HandleHighlightBrush : Brushes.White;
            Canvas.SetLeft(centerScaleCube, centerScreen.X - (size * 0.5));
            Canvas.SetTop(centerScaleCube, centerScreen.Y - (size * 0.5));
            centerScaleCube.IsVisible = isScale;
        }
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
}
