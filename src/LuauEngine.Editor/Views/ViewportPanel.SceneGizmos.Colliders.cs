using LuauEngine.Editor.Core.Camera;
using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using V3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Views;

// 3D and 2D collider wireframes for the selected object
public partial class ViewportPanel
{
    private void DrawSelectedColliders(SceneObject sceneObject)
    {
        Matrix4x4 world = SceneFraming.WorldMatrix(viewModel!.Document, sceneObject);
        BoxColliderComponent? box = sceneObject.GetComponent<BoxColliderComponent>();
        if (box is not null)
        {
            V3 offset = new((float)box.Center.X, (float)box.Center.Y, (float)box.Center.Z);
            V3 half = new((float)box.Size.X * 0.5f, (float)box.Size.Y * 0.5f, (float)box.Size.Z * 0.5f);
            DrawWireBox(world, offset, half, ColliderGizmoBrush, 1.4);
        }

        SphereColliderComponent? sphere = sceneObject.GetComponent<SphereColliderComponent>();
        if (sphere is not null)
        {
            V3 offset = new((float)sphere.Center.X, (float)sphere.Center.Y, (float)sphere.Center.Z);
            float r = (float)sphere.Radius;
            DrawWireCircle(world, offset, V3.UnitX * r, V3.UnitY * r, ColliderGizmoBrush);
            DrawWireCircle(world, offset, V3.UnitX * r, V3.UnitZ * r, ColliderGizmoBrush);
            DrawWireCircle(world, offset, V3.UnitY * r, V3.UnitZ * r, ColliderGizmoBrush);
        }

        CapsuleColliderComponent? capsule = sceneObject.GetComponent<CapsuleColliderComponent>();
        if (capsule is not null)
        {
            DrawCapsuleCollider(world, capsule);
        }

        BoxCollider2DComponent? box2D = sceneObject.GetComponent<BoxCollider2DComponent>();
        if (box2D is not null)
        {
            V3 center = new((float)box2D.Offset.X, (float)box2D.Offset.Y, 0f);
            float hx = (float)box2D.Size.X * 0.5f;
            float hy = (float)box2D.Size.Y * 0.5f;
            V3 c0 = V3.Transform(center + new V3(-hx, -hy, 0f), world);
            V3 c1 = V3.Transform(center + new V3(hx, -hy, 0f), world);
            V3 c2 = V3.Transform(center + new V3(hx, hy, 0f), world);
            V3 c3 = V3.Transform(center + new V3(-hx, hy, 0f), world);
            DrawWorldSegment(c0, c1, ColliderGizmoBrush, 1.5);
            DrawWorldSegment(c1, c2, ColliderGizmoBrush, 1.5);
            DrawWorldSegment(c2, c3, ColliderGizmoBrush, 1.5);
            DrawWorldSegment(c3, c0, ColliderGizmoBrush, 1.5);
        }

        CircleCollider2DComponent? circle2D = sceneObject.GetComponent<CircleCollider2DComponent>();
        if (circle2D is not null)
        {
            V3 offset = new((float)circle2D.Offset.X, (float)circle2D.Offset.Y, 0f);
            float r = (float)circle2D.Radius;
            DrawWireCircle(world, offset, V3.UnitX * r, V3.UnitY * r, ColliderGizmoBrush);
        }
    }

    private void DrawCapsuleCollider(Matrix4x4 world, CapsuleColliderComponent capsule)
    {
        V3 offset = new((float)capsule.Center.X, (float)capsule.Center.Y, (float)capsule.Center.Z);
        float r = (float)capsule.Radius;
        float halfBody = Math.Max(0f, (float)capsule.Length * 0.5f);
        V3 top = offset + (V3.UnitY * halfBody);
        V3 bottom = offset - (V3.UnitY * halfBody);
        DrawWireCircle(world, top, V3.UnitX * r, V3.UnitZ * r, ColliderGizmoBrush);
        DrawWireCircle(world, bottom, V3.UnitX * r, V3.UnitZ * r, ColliderGizmoBrush);

        V3[] offsets = { V3.UnitX * r, -V3.UnitX * r, V3.UnitZ * r, -V3.UnitZ * r };
        foreach (V3 side in offsets)
        {
            DrawWorldSegment(
                V3.Transform(top + side, world),
                V3.Transform(bottom + side, world),
                ColliderGizmoBrush,
                1.3);
        }
    }
}
