namespace LuauEngine.Scene;

internal static class PhysicsComponentValidator
{
    public static void Validate(SceneObject sceneObject)
    {
        ColliderComponent? collider = FindSingleCollider(sceneObject);
        RigidbodyComponent? rigidbody = sceneObject.GetComponent<RigidbodyComponent>();

        if (rigidbody != null)
        {
            if (collider == null)
            {
                throw new SceneSerializationException(
                    $"Scene object '{sceneObject.Name}' has a rigidbody but no collider.");
            }

            ValidateRigidbody(sceneObject.Name, rigidbody);
        }

        if (collider != null)
        {
            ValidateCollider(sceneObject.Name, collider);
        }
    }

    private static ColliderComponent? FindSingleCollider(SceneObject sceneObject)
    {
        ColliderComponent? found = null;
        foreach (EngineComponent component in sceneObject.Components)
        {
            if (component is not ColliderComponent collider)
            {
                continue;
            }

            if (found != null)
            {
                throw new SceneSerializationException(
                    $"Scene object '{sceneObject.Name}' has more than one collider; use at most one.");
            }

            found = collider;
        }

        return found;
    }

    private static void ValidateRigidbody(string objectName, RigidbodyComponent rigidbody)
    {
        bool isDynamic = rigidbody.BodyType == RigidbodyType.Dynamic;
        if (isDynamic && !IsPositiveFinite(rigidbody.Mass))
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has a dynamic rigidbody whose mass must be positive and finite.");
        }

        RequireDamping(objectName, "linear", rigidbody.LinearDamping);
        RequireDamping(objectName, "angular", rigidbody.AngularDamping);
    }

    private static void RequireDamping(string objectName, string kind, double damping)
    {
        bool isInRange = damping >= 0.0 && damping <= 1.0;
        if (!isInRange)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has {kind} damping {damping}; it must be between 0 and 1.");
        }
    }

    private static void ValidateCollider(string objectName, ColliderComponent collider)
    {
        if (collider.Layer < 0 || collider.Layer > ColliderComponent.MaximumLayer)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has collider layer {collider.Layer}; " +
                $"it must be between 0 and {ColliderComponent.MaximumLayer}.");
        }

        RequireFinite(objectName, "center", collider.Center);

        switch (collider)
        {
            case BoxColliderComponent box:
                RequirePositive(objectName, "box size X", box.Size.X);
                RequirePositive(objectName, "box size Y", box.Size.Y);
                RequirePositive(objectName, "box size Z", box.Size.Z);
                break;
            case SphereColliderComponent sphere:
                RequirePositive(objectName, "sphere radius", sphere.Radius);
                break;
            case CapsuleColliderComponent capsule:
                RequirePositive(objectName, "capsule radius", capsule.Radius);
                RequirePositive(objectName, "capsule length", capsule.Length);
                break;
            default:
                throw new SceneSerializationException(
                    $"Collider type {collider.GetType().Name} is not supported.");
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

    private static void RequireFinite(string objectName, string field, Vector3 value)
    {
        bool isFinite = double.IsFinite(value.X) && double.IsFinite(value.Y) && double.IsFinite(value.Z);
        if (!isFinite)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has a collider {field} that is not finite.");
        }
    }

    private static bool IsPositiveFinite(double value)
    {
        return double.IsFinite(value) && value > 0.0;
    }
}
