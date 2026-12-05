using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Matrix4x4 = System.Numerics.Matrix4x4;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Views;

// depth-cued rotation rings (bright front arc, subtle back arc) and live angle-sweep guides
public partial class ViewportPanel
{
    private void HideRotationShapes()
    {
        for (int axis = 0; axis < 3; axis += 1)
        {
            axisRingsBack[axis].IsVisible = false;
            axisRingsFront[axis].IsVisible = false;
        }

        if (rotateBackdrop is not null)
        {
            rotateBackdrop.IsVisible = false;
        }

        if (rotateStartGuide is not null)
        {
            rotateStartGuide.IsVisible = false;
        }

        if (rotateCurrentGuide is not null)
        {
            rotateCurrentGuide.IsVisible = false;
        }
    }

    private void DrawRotationRings(NumericsVector3 center, Point centerScreen, Matrix4x4 world)
    {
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

        if (rotateBackdrop is not null)
        {
            double diameter = GizmoRingScreenRadius * 2.0;
            rotateBackdrop.Width = diameter;
            rotateBackdrop.Height = diameter;
            Canvas.SetLeft(rotateBackdrop, centerScreen.X - GizmoRingScreenRadius);
            Canvas.SetTop(rotateBackdrop, centerScreen.Y - GizmoRingScreenRadius);
            rotateBackdrop.IsVisible = true;
        }

        double radius = WorldLengthForPixels(center, GizmoRingScreenRadius);
        NumericsVector3 camForward = viewModel!.EditorCamera.Forward;
        bool isDragging = dragMode == ViewportDragMode.ToolDrag && activeGizmoAxis >= 0;

        for (int axis = 0; axis < 3; axis += 1)
        {
            (NumericsVector3 u, NumericsVector3 v) = RingBasis(axis, world);
            Points backPoints = new();
            for (int segment = 0; segment <= GizmoRingSegments; segment += 1)
            {
                double angle = segment * 2.0 * Math.PI / GizmoRingSegments;
                NumericsVector3 unitOffset = (u * (float)Math.Cos(angle)) + (v * (float)Math.Sin(angle));
                Point? screen = WorldToScreen(center + (unitOffset * (float)radius));
                if (screen is not null)
                {
                    backPoints.Add(screen.Value);
                }
            }

            bool highlighted = HighlightedHandle == axis;
            IBrush brush = highlighted ? HandleHighlightBrush : BrushForAxis(axis);
            double ringOpacity = isDragging && !highlighted ? 0.25 : 1.0;

            axisRingsBack[axis].Points = backPoints;
            axisRingsBack[axis].Stroke = brush;
            axisRingsBack[axis].Opacity = 0.22 * ringOpacity;
            axisRingsBack[axis].IsVisible = backPoints.Count > 8;

            Points orderedFront = BuildFrontArcPoints(center, u, v, radius, camForward);
            axisRingsFront[axis].Points = orderedFront;
            axisRingsFront[axis].Stroke = brush;
            axisRingsFront[axis].StrokeThickness = highlighted ? 4.0 : 2.7;
            axisRingsFront[axis].Opacity = ringOpacity;
            axisRingsFront[axis].IsVisible = orderedFront.Count > 2;
        }

        UpdateRotationDragGuides(center, centerScreen, radius);
    }

    private Points BuildFrontArcPoints(
        NumericsVector3 center,
        NumericsVector3 u,
        NumericsVector3 v,
        double radius,
        NumericsVector3 camForward)
    {
        Span<bool> isFront = stackalloc bool[GizmoRingSegments];
        int firstBack = -1;
        for (int i = 0; i < GizmoRingSegments; i += 1)
        {
            double angle = i * 2.0 * Math.PI / GizmoRingSegments;
            NumericsVector3 offset = (u * (float)Math.Cos(angle)) + (v * (float)Math.Sin(angle));
            isFront[i] = NumericsVector3.Dot(offset, camForward) <= 0.12f;
            if (!isFront[i] && firstBack < 0)
            {
                firstBack = i;
            }
        }

        Points points = new();
        int start = firstBack < 0 ? 0 : firstBack;
        int count = firstBack < 0 ? GizmoRingSegments + 1 : GizmoRingSegments;
        for (int step = 0; step < count; step += 1)
        {
            int idx = (start + step) % GizmoRingSegments;
            if (!isFront[idx])
            {
                continue;
            }

            double angle = idx * 2.0 * Math.PI / GizmoRingSegments;
            NumericsVector3 offset = (u * (float)Math.Cos(angle)) + (v * (float)Math.Sin(angle));
            Point? screen = WorldToScreen(center + (offset * (float)radius));
            if (screen is not null)
            {
                points.Add(screen.Value);
            }
        }

        return points;
    }

    private void UpdateRotationDragGuides(NumericsVector3 center, Point centerScreen, double radius)
    {
        bool showGuides = dragMode == ViewportDragMode.ToolDrag
            && viewModel is not null
            && viewModel.IsRotateTool
            && activeGizmoAxis >= 0
            && !dragUseScreenRotation
            && !double.IsNaN(dragStartRingAngle);
        if (!showGuides || rotateStartGuide is null || rotateCurrentGuide is null)
        {
            if (rotateStartGuide is not null)
            {
                rotateStartGuide.IsVisible = false;
            }

            if (rotateCurrentGuide is not null)
            {
                rotateCurrentGuide.IsVisible = false;
            }

            return;
        }

        NumericsVector3 startDir = (dragStartU * (float)Math.Cos(dragStartRingAngle))
            + (dragStartV * (float)Math.Sin(dragStartRingAngle));
        double currentAngle = dragStartRingAngle + dragAccumulatedRingRadians;
        NumericsVector3 currentDir = (dragStartU * (float)Math.Cos(currentAngle))
            + (dragStartV * (float)Math.Sin(currentAngle));

        Point? startEnd = WorldToScreen(center + (startDir * (float)radius));
        Point? currentEnd = WorldToScreen(center + (currentDir * (float)radius));
        if (startEnd is null || currentEnd is null)
        {
            rotateStartGuide.IsVisible = false;
            rotateCurrentGuide.IsVisible = false;
            return;
        }

        rotateStartGuide.StartPoint = centerScreen;
        rotateStartGuide.EndPoint = startEnd.Value;
        rotateStartGuide.IsVisible = true;
        rotateCurrentGuide.StartPoint = centerScreen;
        rotateCurrentGuide.EndPoint = currentEnd.Value;
        rotateCurrentGuide.IsVisible = true;
    }
}
