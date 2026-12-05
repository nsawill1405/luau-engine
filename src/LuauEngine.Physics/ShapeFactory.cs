using BepuPhysics;
using BepuPhysics.Collidables;

namespace LuauEngine.Physics;

internal static class ShapeFactory
{
    public static TypedIndex Add(Shapes shapes, ColliderShape shape, float mass, out BodyInertia inertia)
    {
        switch (shape.Kind)
        {
            case ColliderShapeKind.Box:
                Box box = new(shape.BoxSize.X, shape.BoxSize.Y, shape.BoxSize.Z);
                inertia = box.ComputeInertia(mass);
                return shapes.Add(box);
            case ColliderShapeKind.Sphere:
                Sphere sphere = new(shape.Radius);
                inertia = sphere.ComputeInertia(mass);
                return shapes.Add(sphere);
            case ColliderShapeKind.Capsule:
                Capsule capsule = new(shape.Radius, shape.Length);
                inertia = capsule.ComputeInertia(mass);
                return shapes.Add(capsule);
            default:
                throw new InvalidOperationException($"Collider shape {shape.Kind} is not supported.");
        }
    }
}
