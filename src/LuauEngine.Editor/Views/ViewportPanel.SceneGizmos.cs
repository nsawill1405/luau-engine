using Avalonia;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using V3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Views;

// 3D scene gizmo overlays: camera frustums and directional/point light guides.
// collider wireframes live in ViewportPanel.SceneGizmos.Colliders.cs.
public partial class ViewportPanel
{
    private const int GizmoCircleSegments = 28;
    private const float SelectedFrustumFarClamp = 10f;
    private const float UnselectedFrustumFarClamp = 2.6f;

    private static readonly IBrush ColliderGizmoBrush = new SolidColorBrush(Color.Parse("#CC4ADE80"));
    private static readonly IBrush CameraFrustumBrush = new SolidColorBrush(Color.Parse("#CC4ED4F0"));
    private static readonly IBrush CameraFrustumDimBrush = new SolidColorBrush(Color.Parse("#554ED4F0"));
    private static readonly IBrush LightRayBrush = new SolidColorBrush(Color.Parse("#CCF6C945"));

    private readonly List<Line> sceneGizmoLinePool = new();
    private int sceneGizmoLineCursor;

    public int VisibleSceneGizmoLineCount => sceneGizmoLineCursor;

    private void InitialiseSceneGizmos()
    {
    }

    private void UpdateSceneGizmos()
    {
        sceneGizmoLineCursor = 0;
        bool visible = viewModel is not null
            && viewModel.CanEditScene
            && !viewModel.IsPlaying
            && viewModel.ShowSceneGizmos
            && Bounds.Width > 0.0
            && Bounds.Height > 0.0;
        if (!visible)
        {
            HideUnusedSceneGizmoLines();
            return;
        }

        SceneObject? selected = viewModel!.SelectedNode?.SceneObject;

        if (!viewModel.UseSceneCamera)
        {
            foreach (SceneObject sceneObject in viewModel.Document.Objects)
            {
                CameraComponent? camera = sceneObject.GetComponent<CameraComponent>();
                if (camera is null)
                {
                    continue;
                }

                bool isSelected = selected is not null && selected.Id == sceneObject.Id;
                IBrush brush = isSelected ? CameraFrustumBrush : CameraFrustumDimBrush;
                float farClamp = isSelected ? SelectedFrustumFarClamp : UnselectedFrustumFarClamp;
                DrawCameraFrustum(sceneObject, camera, brush, isSelected ? 1.5 : 1.0, farClamp);
            }
        }

        if (selected is not null)
        {
            DrawSelectedColliders(selected);
            LightComponent? light = selected.GetComponent<LightComponent>();
            if (light is not null)
            {
                DrawLightGizmo(selected, light);
            }
        }

        HideUnusedSceneGizmoLines();
    }

    private void DrawCameraFrustum(
        SceneObject sceneObject,
        CameraComponent camera,
        IBrush brush,
        double thickness,
        float farClamp)
    {
        Matrix4x4 world = SceneFraming.WorldMatrix(viewModel!.Document, sceneObject);
        V3 origin = world.Translation;
        V3 forward = V3.Normalize(V3.TransformNormal(V3.UnitZ, world));
        V3 right = V3.Normalize(V3.TransformNormal(V3.UnitX, world));
        V3 up = V3.Normalize(V3.TransformNormal(V3.UnitY, world));

        float near = Math.Max(0.2f, (float)camera.NearClip);
        float far = Math.Clamp((float)camera.FarClip, near + 0.5f, farClamp);
        float aspect = Bounds.Height > 0.0 ? (float)(Bounds.Width / Bounds.Height) : 16f / 9f;

        float nearHalfH;
        float farHalfH;
        if (camera.Projection == CameraProjection.Orthographic)
        {
            nearHalfH = (float)camera.OrthographicSize;
            farHalfH = nearHalfH;
        }
        else
        {
            float tanHalf = MathF.Tan((float)(camera.FieldOfViewDegrees * 0.5 * Math.PI / 180.0));
            nearHalfH = near * tanHalf;
            farHalfH = far * tanHalf;
        }

        float nearHalfW = nearHalfH * aspect;
        float farHalfW = farHalfH * aspect;

        V3 nc = origin + (forward * near);
        V3 fc = origin + (forward * far);
        V3[] nearCorners =
        {
            nc - (right * nearHalfW) + (up * nearHalfH),
            nc + (right * nearHalfW) + (up * nearHalfH),
            nc + (right * nearHalfW) - (up * nearHalfH),
            nc - (right * nearHalfW) - (up * nearHalfH),
        };
        V3[] farCorners =
        {
            fc - (right * farHalfW) + (up * farHalfH),
            fc + (right * farHalfW) + (up * farHalfH),
            fc + (right * farHalfW) - (up * farHalfH),
            fc - (right * farHalfW) - (up * farHalfH),
        };

        for (int i = 0; i < 4; i += 1)
        {
            int next = (i + 1) % 4;
            DrawWorldSegment(nearCorners[i], nearCorners[next], brush, thickness);
            DrawWorldSegment(farCorners[i], farCorners[next], brush, thickness);
            DrawWorldSegment(nearCorners[i], farCorners[i], brush, thickness);
        }

        V3 topMid = fc + (up * (farHalfH * 1.22f));
        DrawWorldSegment(farCorners[0], topMid, brush, thickness);
        DrawWorldSegment(farCorners[1], topMid, brush, thickness);
    }

    private void DrawLightGizmo(SceneObject sceneObject, LightComponent light)
    {
        Matrix4x4 world = SceneFraming.WorldMatrix(viewModel!.Document, sceneObject);
        V3 origin = world.Translation;
        if (light.Kind == LightKind.Point)
        {
            DrawWireCircle(world, V3.Zero, V3.UnitX * 0.8f, V3.UnitY * 0.8f, LightRayBrush);
            DrawWireCircle(world, V3.Zero, V3.UnitX * 0.8f, V3.UnitZ * 0.8f, LightRayBrush);
            return;
        }

        V3 forward = V3.Normalize(V3.TransformNormal(V3.UnitZ, world));
        V3 right = V3.Normalize(V3.TransformNormal(V3.UnitX, world));
        V3 up = V3.Normalize(V3.TransformNormal(V3.UnitY, world));
        float rayLength = 2.6f;

        if (light.Kind == LightKind.Spot)
        {
            double outerRadians = light.OuterConeAngleDegrees * Math.PI / 180.0;
            float coneRadius = rayLength * (float)Math.Tan(outerRadians);
            V3 endCenter = origin + (forward * rayLength);
            for (int i = 0; i < 8; i += 1)
            {
                double angle = i * Math.PI * 0.25;
                V3 rimOffset = (right * (float)(Math.Cos(angle) * coneRadius))
                    + (up * (float)(Math.Sin(angle) * coneRadius));
                DrawWorldSegment(origin, endCenter + rimOffset, LightRayBrush, 1.2);
            }

            for (int i = 0; i < 8; i += 1)
            {
                double startAngle = i * Math.PI * 0.25;
                double endAngle = (i + 1) * Math.PI * 0.25;
                V3 start = endCenter
                    + (right * (float)(Math.Cos(startAngle) * coneRadius))
                    + (up * (float)(Math.Sin(startAngle) * coneRadius));
                V3 end = endCenter
                    + (right * (float)(Math.Cos(endAngle) * coneRadius))
                    + (up * (float)(Math.Sin(endAngle) * coneRadius));
                DrawWorldSegment(start, end, LightRayBrush, 1.2);
            }

            return;
        }

        float ringRadius = 0.45f;
        DrawWorldSegment(origin, origin + (forward * rayLength), LightRayBrush, 1.8);
        for (int i = 0; i < 4; i += 1)
        {
            double angle = i * Math.PI * 0.5;
            V3 radial = (right * (float)(Math.Cos(angle) * ringRadius))
                + (up * (float)(Math.Sin(angle) * ringRadius));
            DrawWorldSegment(origin + radial, origin + radial + (forward * rayLength), LightRayBrush, 1.2);
        }
    }

    private void DrawWireBox(Matrix4x4 world, V3 offset, V3 half, IBrush brush, double thickness)
    {
        Span<V3> corners = stackalloc V3[8];
        for (int corner = 0; corner < 8; corner += 1)
        {
            float x = offset.X + ((corner & 1) == 0 ? -half.X : half.X);
            float y = offset.Y + ((corner & 2) == 0 ? -half.Y : half.Y);
            float z = offset.Z + ((corner & 4) == 0 ? -half.Z : half.Z);
            corners[corner] = V3.Transform(new V3(x, y, z), world);
        }

        foreach ((int a, int b) in CubeEdges)
        {
            DrawWorldSegment(corners[a], corners[b], brush, thickness);
        }
    }

    private void DrawWireCircle(Matrix4x4 world, V3 localCenter, V3 localU, V3 localV, IBrush brush)
    {
        V3 previous = V3.Transform(localCenter + localU, world);
        for (int i = 1; i <= GizmoCircleSegments; i += 1)
        {
            double angle = i * 2.0 * Math.PI / GizmoCircleSegments;
            V3 local = localCenter + (localU * (float)Math.Cos(angle)) + (localV * (float)Math.Sin(angle));
            V3 current = V3.Transform(local, world);
            DrawWorldSegment(previous, current, brush, 1.3);
            previous = current;
        }
    }

    private void DrawWorldSegment(V3 startWorld, V3 endWorld, IBrush brush, double thickness)
    {
        Point? start = WorldToScreen(startWorld);
        Point? end = WorldToScreen(endWorld);
        if (start is null || end is null)
        {
            return;
        }

        Line line = RentSceneGizmoLine();
        line.StartPoint = start.Value;
        line.EndPoint = end.Value;
        line.Stroke = brush;
        line.StrokeThickness = thickness;
        line.IsVisible = true;
    }

    private Line RentSceneGizmoLine()
    {
        if (sceneGizmoLineCursor >= sceneGizmoLinePool.Count)
        {
            Line created = new()
            {
                IsHitTestVisible = false,
                IsVisible = false,
            };
            GizmoOverlay.Children.Insert(0, created);
            sceneGizmoLinePool.Add(created);
        }

        Line line = sceneGizmoLinePool[sceneGizmoLineCursor];
        sceneGizmoLineCursor += 1;
        return line;
    }

    private void HideUnusedSceneGizmoLines()
    {
        for (int index = sceneGizmoLineCursor; index < sceneGizmoLinePool.Count; index += 1)
        {
            sceneGizmoLinePool[index].IsVisible = false;
        }
    }
}
