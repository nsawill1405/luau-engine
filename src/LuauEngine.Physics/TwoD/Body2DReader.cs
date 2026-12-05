using LuauEngine.Scene;

namespace LuauEngine.Physics.TwoD;

internal static class Body2DReader
{
    public static Collider2DComponent? FindCollider(EcsWorld world, Entity entity)
    {
        List<Collider2DComponent> colliders = new();
        if (world.TryGetComponent(entity, out BoxCollider2DComponent? box))
        {
            colliders.Add(box);
        }

        if (world.TryGetComponent(entity, out CircleCollider2DComponent? circle))
        {
            colliders.Add(circle);
        }

        if (colliders.Count > 1)
        {
            throw new InvalidOperationException($"Entity {entity.Id} has more than one 2D collider; use at most one.");
        }

        if (colliders.Count == 0)
        {
            return null;
        }

        return colliders[0];
    }

    public static Body2DDefinition Read(
        Entity entity,
        TransformComponent transform,
        Collider2DComponent collider,
        Rigidbody2DComponent? rigidbody)
    {
        if (collider.Layer < 0 || collider.Layer > ColliderComponent.MaximumLayer)
        {
            throw new InvalidOperationException(
                $"Entity {entity.Id} has 2D collider layer {collider.Layer}; it must be between 0 and 31.");
        }

        double friction = RequireUnitRange(entity, "friction", collider.Friction);
        double bounciness = RequireUnitRange(entity, "bounciness", collider.Bounciness);
        BodyKind kind = ReadKind(rigidbody);
        double inverseMass = 0.0;
        double gravityScale = 0.0;
        double linearDamping = 0.0;
        if (kind == BodyKind.Dynamic)
        {
            double mass = RequirePositive(entity, "mass", rigidbody!.Mass);
            inverseMass = 1.0 / mass;
            gravityScale = RequireFinite(entity, "gravity scale", rigidbody.GravityScale);
            linearDamping = RequireUnitRange(entity, "linear damping", rigidbody.LinearDamping);
        }

        Vec2 scale = new(Math.Abs(transform.Scale.X), Math.Abs(transform.Scale.Y));
        Shape2D shape = ReadShape(entity, collider, scale);
        Vec2 scaledOffset = new(collider.Offset.X * transform.Scale.X, collider.Offset.Y * transform.Scale.Y);
        return new Body2DDefinition(
            kind,
            shape,
            scaledOffset,
            inverseMass,
            gravityScale,
            linearDamping,
            friction,
            bounciness,
            collider.Layer,
            collider.CollidesWith,
            collider.IsTrigger);
    }

    private static BodyKind ReadKind(Rigidbody2DComponent? rigidbody)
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
            _ => throw new InvalidOperationException($"2D body type {rigidbody.BodyType} is not supported.")
        };
    }

    private static Shape2D ReadShape(Entity entity, Collider2DComponent collider, Vec2 scale)
    {
        switch (collider)
        {
            case BoxCollider2DComponent box:
                double sizeX = RequirePositive(entity, "2D box size X", box.Size.X * scale.X);
                double sizeY = RequirePositive(entity, "2D box size Y", box.Size.Y * scale.Y);
                Vec2 halfExtents = new(sizeX * 0.5, sizeY * 0.5);
                return Shape2D.Box(halfExtents);
            case CircleCollider2DComponent circle:
                double largestScale = Math.Max(scale.X, scale.Y);
                double radius = RequirePositive(entity, "2D circle radius", circle.Radius * largestScale);
                return Shape2D.Circle(radius);
            default:
                throw new InvalidOperationException($"2D collider type {collider.GetType().Name} is not supported.");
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

    private static double RequireFinite(Entity entity, string field, double value)
    {
        if (!double.IsFinite(value))
        {
            throw new InvalidOperationException($"Entity {entity.Id} has 2D {field} {value}; it must be finite.");
        }

        return value;
    }

    private static double RequireUnitRange(Entity entity, string field, double value)
    {
        bool isInRange = value >= 0.0 && value <= 1.0;
        if (!isInRange)
        {
            throw new InvalidOperationException(
                $"Entity {entity.Id} has 2D {field} {value}; it must be between 0 and 1.");
        }

        return value;
    }
}
