namespace LuauEngine.Scene;

internal static class Physics2DComponentValidator
{
    public static void Validate(SceneObject sceneObject)
    {
        Collider2DComponent? collider = FindSingleCollider(sceneObject);
        Rigidbody2DComponent? rigidbody = sceneObject.GetComponent<Rigidbody2DComponent>();
        bool hasPhysics2D = collider != null || rigidbody != null;
        if (!hasPhysics2D)
        {
            return;
        }

        if (HasPhysics3D(sceneObject))
        {
            throw new SceneSerializationException(
                $"Scene object '{sceneObject.Name}' mixes 2D and 3D physics components; use one kind per object.");
        }

        if (rigidbody != null)
        {
            if (collider == null)
            {
                throw new SceneSerializationException(
                    $"Scene object '{sceneObject.Name}' has a 2D rigidbody but no 2D collider.");
            }

            ValidateRigidbody(sceneObject.Name, rigidbody);
        }

        if (collider != null)
        {
            ValidateCollider(sceneObject.Name, collider);
        }
    }

    private static Collider2DComponent? FindSingleCollider(SceneObject sceneObject)
    {
        Collider2DComponent? found = null;
        foreach (EngineComponent component in sceneObject.Components)
        {
            if (component is not Collider2DComponent collider)
            {
                continue;
            }

            if (found != null)
            {
                throw new SceneSerializationException(
                    $"Scene object '{sceneObject.Name}' has more than one 2D collider; use at most one.");
            }

            found = collider;
        }

        return found;
    }

    private static bool HasPhysics3D(SceneObject sceneObject)
    {
        foreach (EngineComponent component in sceneObject.Components)
        {
            if (component is ColliderComponent || component is RigidbodyComponent)
            {
                return true;
            }
        }

        return false;
    }

    private static void ValidateRigidbody(string objectName, Rigidbody2DComponent rigidbody)
    {
        if (!Enum.IsDefined(rigidbody.BodyType))
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has 2D body type {rigidbody.BodyType}, which is not supported.");
        }

        bool isDynamic = rigidbody.BodyType == RigidbodyType.Dynamic;
        if (isDynamic && !IsPositiveFinite(rigidbody.Mass))
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has a dynamic 2D rigidbody whose mass must be positive and finite.");
        }

        if (!double.IsFinite(rigidbody.GravityScale))
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has 2D gravity scale {rigidbody.GravityScale}; it must be finite.");
        }

        RequireUnitRange(objectName, "2D linear damping", rigidbody.LinearDamping);
    }

    private static void ValidateCollider(string objectName, Collider2DComponent collider)
    {
        if (collider.Layer < 0 || collider.Layer > ColliderComponent.MaximumLayer)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has 2D collider layer {collider.Layer}; " +
                $"it must be between 0 and {ColliderComponent.MaximumLayer}.");
        }

        bool isOffsetFinite = double.IsFinite(collider.Offset.X) && double.IsFinite(collider.Offset.Y);
        if (!isOffsetFinite)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has a 2D collider offset that is not finite.");
        }

        RequireUnitRange(objectName, "2D collider friction", collider.Friction);
        RequireUnitRange(objectName, "2D collider bounciness", collider.Bounciness);

        switch (collider)
        {
            case BoxCollider2DComponent box:
                RequirePositive(objectName, "2D box size X", box.Size.X);
                RequirePositive(objectName, "2D box size Y", box.Size.Y);
                break;
            case CircleCollider2DComponent circle:
                RequirePositive(objectName, "2D circle radius", circle.Radius);
                break;
            default:
                throw new SceneSerializationException(
                    $"2D collider type {collider.GetType().Name} is not supported.");
        }
    }

    private static void RequireUnitRange(string objectName, string field, double value)
    {
        bool isInRange = value >= 0.0 && value <= 1.0;
        if (!isInRange)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has {field} {value}; it must be between 0 and 1.");
        }
    }

    private static void RequirePositive(string objectName, string field, double value)
    {
        if (!IsPositiveFinite(value))
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has {field} {value}; it must be positive and finite.");
        }
    }

    private static bool IsPositiveFinite(double value)
    {
        return double.IsFinite(value) && value > 0.0;
    }
}
