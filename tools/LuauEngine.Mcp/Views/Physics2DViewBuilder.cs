using LuauEngine.Scene;

namespace LuauEngine.Mcp.Views;

public static class Physics2DViewBuilder
{
    public static Rigidbody2DView BuildRigidbody(Rigidbody2DComponent rigidbody)
    {
        return new Rigidbody2DView(
            rigidbody.BodyType.ToString(),
            rigidbody.Mass,
            rigidbody.GravityScale,
            rigidbody.LinearDamping);
    }

    public static ComponentView BuildCollider(Collider2DComponent collider)
    {
        double[] offset = ToArray(collider.Offset);
        return collider switch
        {
            BoxCollider2DComponent box => new BoxCollider2DView(
                ToArray(box.Size),
                offset,
                box.IsTrigger,
                box.Layer,
                box.CollidesWith,
                box.Friction,
                box.Bounciness),
            CircleCollider2DComponent circle => new CircleCollider2DView(
                circle.Radius,
                offset,
                circle.IsTrigger,
                circle.Layer,
                circle.CollidesWith,
                circle.Friction,
                circle.Bounciness),
            _ => throw new InvalidOperationException(
                "2D collider type " + collider.GetType().Name + " has no scene view.")
        };
    }

    private static double[] ToArray(Vector2 vector)
    {
        return new[] { vector.X, vector.Y };
    }
}
