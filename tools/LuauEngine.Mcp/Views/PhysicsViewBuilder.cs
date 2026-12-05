using LuauEngine.Scene;

namespace LuauEngine.Mcp.Views;

public static class PhysicsViewBuilder
{
    public static RigidbodyView BuildRigidbody(RigidbodyComponent rigidbody)
    {
        return new RigidbodyView(
            rigidbody.BodyType.ToString(),
            rigidbody.Mass,
            rigidbody.LinearDamping,
            rigidbody.AngularDamping,
            rigidbody.UseGravity,
            rigidbody.FreezeRotation);
    }

    public static ComponentView BuildCollider(ColliderComponent collider)
    {
        double[] center = ToArray(collider.Center);
        return collider switch
        {
            BoxColliderComponent box => new BoxColliderView(
                ToArray(box.Size),
                center,
                box.IsTrigger,
                box.Layer,
                box.CollidesWith),
            SphereColliderComponent sphere => new SphereColliderView(
                sphere.Radius,
                center,
                sphere.IsTrigger,
                sphere.Layer,
                sphere.CollidesWith),
            CapsuleColliderComponent capsule => new CapsuleColliderView(
                capsule.Radius,
                capsule.Length,
                center,
                capsule.IsTrigger,
                capsule.Layer,
                capsule.CollidesWith),
            _ => throw new InvalidOperationException(
                "Collider type " + collider.GetType().Name + " has no scene view.")
        };
    }

    private static double[] ToArray(Vector3 vector)
    {
        return new[] { vector.X, vector.Y, vector.Z };
    }
}
