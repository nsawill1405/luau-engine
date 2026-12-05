namespace LuauEngine.Scene;

// 2D colliders live on the world XY plane and ignore the transform rotation
public abstract class Collider2DComponent : EngineComponent
{
    public const double DefaultFriction = 0.4;

    public Vector2 Offset { get; set; } = Vector2.Zero;

    public bool IsTrigger { get; set; }

    public int Layer { get; set; }

    public uint CollidesWith { get; set; } = uint.MaxValue;

    public double Friction { get; set; } = DefaultFriction;

    public double Bounciness { get; set; }

    protected void CopySharedFieldsTo(Collider2DComponent target)
    {
        target.Offset = Offset;
        target.IsTrigger = IsTrigger;
        target.Layer = Layer;
        target.CollidesWith = CollidesWith;
        target.Friction = Friction;
        target.Bounciness = Bounciness;
    }
}
