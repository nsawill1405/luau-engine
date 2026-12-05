using LuauEngine.Scene;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Physics;

internal static class BodyDefinitionReader
{
    public static ColliderComponent? FindCollider(EcsWorld world, Entity entity)
    {
        List<ColliderComponent> colliders = new();
        if (world.TryGetComponent(entity, out BoxColliderComponent? box))
        {
            colliders.Add(box);
        }

        if (world.TryGetComponent(entity, out SphereColliderComponent? sphere))
        {
            colliders.Add(sphere);
        }

        if (world.TryGetComponent(entity, out CapsuleColliderComponent? capsule))
        {
            colliders.Add(capsule);
        }

        if (colliders.Count > 1)
        {
            throw new InvalidOperationException($"Entity {entity.Id} has more than one collider; use at most one.");
        }

        if (colliders.Count == 0)
        {
            return null;
        }

        return colliders[0];
    }

    public static BodyDefinition Read(
        Entity entity,
        TransformComponent transform,
        ColliderComponent collider,
        RigidbodyComponent? rigidbody)
    {
        if (collider.Layer < 0 || collider.Layer > ColliderComponent.MaximumLayer)
        {
            throw new InvalidOperationException(
                $"Entity {entity.Id} has collider layer {collider.Layer}; it must be between 0 and 31.");
        }

        BodyKind kind = ReadKind(rigidbody);
        float mass = 0.0f;
        bool freezeRotation = false;
        if (kind == BodyKind.Dynamic)
        {
            mass = (float)RequirePositive(entity, "mass", rigidbody!.Mass);
            freezeRotation = rigidbody.FreezeRotation;
        }

        Vector3 scale = transform.Scale;
        ColliderShape shape = ReadShape(entity, collider, scale);
        Vector3 scaledCenter = new(
            collider.Center.X * scale.X,
            collider.Center.Y * scale.Y,
            collider.Center.Z * scale.Z);
        NumericsVector3 center = PoseMath.ToNumerics(scaledCenter);
        CollidableInfo info = new(entity, collider.Layer, collider.CollidesWith, collider.IsTrigger);
        return new BodyDefinition(kind, shape, center, mass, freezeRotation, info);
    }

    public static BodyMotion ReadMotion(Entity entity, RigidbodyComponent? rigidbody)
    {
        if (rigidbody == null)
        {
            return new BodyMotion(UseGravity: false, LinearDamping: 0.0f, AngularDamping: 0.0f);
        }

        float linearDamping = RequireDamping(entity, "linear", rigidbody.LinearDamping);
        float angularDamping = RequireDamping(entity, "angular", rigidbody.AngularDamping);
        return new BodyMotion(rigidbody.UseGravity, linearDamping, angularDamping);
    }

    private static BodyKind ReadKind(RigidbodyComponent? rigidbody)
    {
        if (rigidbody == null)
        {
            return BodyKind.Static;
        }

        return rigidbody.BodyType switch
        {
            RigidbodyType.Dynamic => BodyKind.Dynamic,
            RigidbodyType.Kinematic => BodyKind.Kinematic,
            RigidbodyType.Static => BodyKind.Static,
            _ => throw new InvalidOperationException($"Rigidbody type {rigidbody.BodyType} is not supported.")
        };
    }

    private static ColliderShape ReadShape(Entity entity, ColliderComponent collider, Vector3 scale)
    {
        double scaleX = Math.Abs(scale.X);
        double scaleY = Math.Abs(scale.Y);
        double scaleZ = Math.Abs(scale.Z);

        switch (collider)
        {
            case BoxColliderComponent box:
                double sizeX = RequirePositive(entity, "box size X", box.Size.X * scaleX);
                double sizeY = RequirePositive(entity, "box size Y", box.Size.Y * scaleY);
                double sizeZ = RequirePositive(entity, "box size Z", box.Size.Z * scaleZ);
                NumericsVector3 boxSize = new((float)sizeX, (float)sizeY, (float)sizeZ);
                return new ColliderShape(ColliderShapeKind.Box, boxSize, 0.0f, 0.0f);
            case SphereColliderComponent sphere:
                double largestScale = Math.Max(scaleX, Math.Max(scaleY, scaleZ));
                double sphereRadius = RequirePositive(entity, "sphere radius", sphere.Radius * largestScale);
                return new ColliderShape(ColliderShapeKind.Sphere, NumericsVector3.Zero, (float)sphereRadius, 0.0f);
            case CapsuleColliderComponent capsule:
                double radialScale = Math.Max(scaleX, scaleZ);
                double capsuleRadius = RequirePositive(entity, "capsule radius", capsule.Radius * radialScale);
                double capsuleLength = RequirePositive(entity, "capsule length", capsule.Length * scaleY);
                return new ColliderShape(
                    ColliderShapeKind.Capsule,
                    NumericsVector3.Zero,
                    (float)capsuleRadius,
                    (float)capsuleLength);
            default:
                throw new InvalidOperationException($"Collider type {collider.GetType().Name} is not supported.");
        }
    }

    private static double RequirePositive(Entity entity, string field, double value)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            throw new InvalidOperationException(
                $"Entity {entity.Id} has {field} {value} after scaling; it must be positive and finite.");
        }

        return value;
    }

    private static float RequireDamping(Entity entity, string kind, double damping)
    {
        bool isInRange = damping >= 0.0 && damping <= 1.0;
        if (!isInRange)
        {
            throw new InvalidOperationException(
                $"Entity {entity.Id} has {kind} damping {damping}; it must be between 0 and 1.");
        }

        return (float)damping;
    }
}
