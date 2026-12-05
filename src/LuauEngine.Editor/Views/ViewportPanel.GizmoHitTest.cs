using Avalonia;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using NumericsVector3 = System.Numerics.Vector3;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Editor.Views;

// screen projection, world-size scaling, and closest-handle hit-testing for viewport gizmos
public partial class ViewportPanel
{
    // projects a world point into viewport pixels; null when behind the camera
    private Point? WorldToScreen(NumericsVector3 world)
    {
        if (viewModel is null || Bounds.Width <= 0.0 || Bounds.Height <= 0.0)
        {
            return null;
        }

        float aspectRatio = (float)(Bounds.Width / Bounds.Height);
        RenderCamera camera = viewModel.EditorCamera.ToRenderCamera(
            aspectRatio,
            SceneRenderExtractor.DefaultNearClip,
            SceneRenderExtractor.DefaultFarClip);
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

    // the world length that projects to a fixed pixel size at the object's depth
    private double WorldLengthForPixels(NumericsVector3 center, double pixels)
    {
        double distance = Math.Max((center - viewModel!.EditorCamera.Position).Length(), 0.1);
        double halfFov = EditorCamera.FieldOfViewDegrees * 0.5 * Math.PI / 180.0;
        double worldPerPixel = 2.0 * distance * Math.Tan(halfFov) / Math.Max(Bounds.Height, 1.0);
        return worldPerPixel * pixels;
    }

    private (NumericsVector3 U, NumericsVector3 V) RingBasis(int axis, Matrix4x4 world)
    {
        if (viewModel is not null && viewModel.UseWorldSpace)
        {
            return (AxisDirections[(axis + 1) % 3], AxisDirections[(axis + 2) % 3]);
        }

        NumericsVector3 u = NumericsVector3.TransformNormal(AxisDirections[(axis + 1) % 3], world);
        NumericsVector3 v = NumericsVector3.TransformNormal(AxisDirections[(axis + 2) % 3], world);
        return (NumericsVector3.Normalize(u), NumericsVector3.Normalize(v));
    }

    // public helper used by UI tests to locate a gizmo axis endpoint in viewport local pixels
    public Point? GetGizmoAxisScreenEnd(int axis)
    {
        if (viewModel is null || viewModel.SelectedNode is null || viewModel.SelectedNode.IsSceneRoot)
        {
            return null;
        }

        SceneObject sceneObject = viewModel.SelectedNode.RequireSceneObject();
        Matrix4x4 world = SceneFraming.WorldMatrix(viewModel.Document, sceneObject);
        NumericsVector3 center = world.Translation;
        double axisLength = WorldLengthForPixels(center, GizmoAxisScreenLength);
        NumericsVector3 direction = AxisDirectionInWorld(axis, world);
        return WorldToScreen(center + (direction * (float)axisLength));
    }

    // public helper used by UI tests to locate a point on a rotation ring in viewport local pixels
    public Point? GetGizmoRingScreenPoint(int axis, double angleRadians)
    {
        if (viewModel is null || viewModel.SelectedNode is null || viewModel.SelectedNode.IsSceneRoot)
        {
            return null;
        }

        SceneObject sceneObject = viewModel.SelectedNode.RequireSceneObject();
        Matrix4x4 world = SceneFraming.WorldMatrix(viewModel.Document, sceneObject);
        NumericsVector3 center = world.Translation;
        double radius = WorldLengthForPixels(center, GizmoRingScreenRadius);
        (NumericsVector3 u, NumericsVector3 v) = RingBasis(axis, world);
        NumericsVector3 offset = (u * (float)Math.Cos(angleRadians)) + (v * (float)Math.Sin(angleRadians));
        return WorldToScreen(center + (offset * (float)radius));
    }

    // which gizmo handle is under the cursor, or -1; always picks the closest handle
    private int HitTestGizmo(Point point)
    {
        if (viewModel is null || viewModel.IsSelectTool
            || viewModel.SelectedNode is null || viewModel.SelectedNode.IsSceneRoot)
        {
            return -1;
        }

        SceneObject sceneObject = viewModel.SelectedNode.RequireSceneObject();
        bool isGuiOnly = (sceneObject.GetComponent<ScreenGuiComponent>() is not null
            || sceneObject.GetComponent<GuiElementComponent>() is not null)
            && sceneObject.GetComponent<MeshRendererComponent>() is null
            && sceneObject.GetComponent<SpriteRendererComponent>() is null;
        if (isGuiOnly)
        {
            return -1;
        }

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

        Vector ballDelta = point - centerScreen.Value;
        if (Math.Sqrt((ballDelta.X * ballDelta.X) + (ballDelta.Y * ballDelta.Y)) <= 10.0)
        {
            return CenterBallHandle;
        }

        if (viewModel.IsMoveTool)
        {
            int planeHit = HitTestPlaneHandles(point, center, world);
            if (planeHit >= 0)
            {
                return planeHit;
            }
        }

        return HitTestAxisLines(point, center, centerScreen.Value, world);
    }

    private int HitTestPlaneHandles(Point point, NumericsVector3 center, Matrix4x4 world)
    {
        double axisLength = WorldLengthForPixels(center, GizmoAxisScreenLength);
        double centerOffset = axisLength * (GizmoPlaneOffsetRatio + (GizmoPlaneSizeRatio * 0.5));
        NumericsVector3 camForward = viewModel!.EditorCamera.Forward;
        int bestPlane = -1;
        double bestDistance = 14.0;

        for (int normal = 0; normal < 3; normal += 1)
        {
            NumericsVector3 normalDir = AxisDirectionInWorld(normal, world);
            if (Math.Abs(NumericsVector3.Dot(camForward, normalDir)) < 0.18f)
            {
                continue;
            }

            NumericsVector3 dirA = AxisDirectionInWorld((normal + 1) % 3, world);
            NumericsVector3 dirB = AxisDirectionInWorld((normal + 2) % 3, world);
            NumericsVector3 squareMid = center + ((dirA + dirB) * (float)centerOffset);
            Point? mid2d = WorldToScreen(squareMid);
            if (mid2d is null)
            {
                continue;
            }

            Vector delta = point - mid2d.Value;
            double distance = Math.Sqrt((delta.X * delta.X) + (delta.Y * delta.Y));
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestPlane = 3 + normal;
            }
        }

        return bestPlane;
    }

    private int HitTestAxisLines(Point point, NumericsVector3 center, Point centerScreen, Matrix4x4 world)
    {
        double axisLength = WorldLengthForPixels(center, GizmoAxisScreenLength);
        int bestAxis = -1;
        double bestDistance = GizmoHitDistancePixels;

        for (int axis = 0; axis < 3; axis += 1)
        {
            NumericsVector3 direction = AxisDirectionInWorld(axis, world);
            Point? endScreen = WorldToScreen(center + (direction * (float)axisLength));
            if (endScreen is null)
            {
                continue;
            }

            double distance = DistanceToSegment(point, centerScreen, endScreen.Value);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestAxis = axis;
            }
        }

        return bestAxis;
    }

    private int HitTestRings(Point point, NumericsVector3 center, Matrix4x4 world)
    {
        double radius = WorldLengthForPixels(center, GizmoRingScreenRadius);
        NumericsVector3 camForward = viewModel!.EditorCamera.Forward;
        int bestFrontAxis = -1;
        double bestFrontDistance = GizmoHitDistancePixels;
        int bestBackAxis = -1;
        double bestBackDistance = GizmoHitDistancePixels;

        for (int axis = 0; axis < 3; axis += 1)
        {
            (NumericsVector3 u, NumericsVector3 v) = RingBasis(axis, world);
            for (int segment = 0; segment < GizmoRingSegments; segment += 1)
            {
                double angle = segment * 2.0 * Math.PI / GizmoRingSegments;
                NumericsVector3 unitOffset = (u * (float)Math.Cos(angle)) + (v * (float)Math.Sin(angle));
                Point? screen = WorldToScreen(center + (unitOffset * (float)radius));
                if (screen is null)
                {
                    continue;
                }

                Vector ringDelta = screen.Value - point;
                double distance = Math.Sqrt((ringDelta.X * ringDelta.X) + (ringDelta.Y * ringDelta.Y));
                bool isFront = NumericsVector3.Dot(unitOffset, camForward) <= 0.12f;
                if (isFront && distance < bestFrontDistance)
                {
                    bestFrontDistance = distance;
                    bestFrontAxis = axis;
                }
                else if (!isFront && distance < bestBackDistance)
                {
                    bestBackDistance = distance;
                    bestBackAxis = axis;
                }
            }
        }

        return bestFrontAxis >= 0 ? bestFrontAxis : bestBackAxis;
    }

    private static double DistanceToSegment(Point point, Point start, Point end)
    {
        Vector segment = end - start;
        double lengthSquared = (segment.X * segment.X) + (segment.Y * segment.Y);
        if (lengthSquared < 1e-9)
        {
            Vector zero = point - start;
            return Math.Sqrt((zero.X * zero.X) + (zero.Y * zero.Y));
        }

        double t = (((point.X - start.X) * segment.X) + ((point.Y - start.Y) * segment.Y)) / lengthSquared;
        t = Math.Clamp(t, 0.0, 1.0);
        Point closest = start + (segment * t);
        Vector delta = point - closest;
        return Math.Sqrt((delta.X * delta.X) + (delta.Y * delta.Y));
    }

    // closest parameter s along line (axisOrigin + s * axisDirection) to a picking ray
    private static double ClosestParameterOnAxis(Ray3 ray, NumericsVector3 axisOrigin, NumericsVector3 axisDirection)
    {
        NumericsVector3 offset = ray.Origin - axisOrigin;
        float axisDotRay = NumericsVector3.Dot(axisDirection, ray.Direction);
        float axisDotOffset = NumericsVector3.Dot(axisDirection, offset);
        float rayDotOffset = NumericsVector3.Dot(ray.Direction, offset);
        float denominator = 1.0f - (axisDotRay * axisDotRay);
        if (Math.Abs(denominator) < 1e-6f)
        {
            return axisDotOffset;
        }

        return (axisDotOffset - (axisDotRay * rayDotOffset)) / denominator;
    }
}
