namespace LuauEngine.Scene;

public abstract class ColliderComponent : EngineComponent
{
    public const int MaximumLayer = 31;

    public Vector3 Center { get; set; } = Vector3.Zero;

    public bool IsTrigger { get; set; }

    public int Layer { get; set; }

    public uint CollidesWith { get; set; } = uint.MaxValue;

    protected void CopySharedFieldsTo(ColliderComponent target)
    {
        target.Center = Center;
        target.IsTrigger = IsTrigger;
        target.Layer = Layer;
        target.CollidesWith = CollidesWith;
    }
}
