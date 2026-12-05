namespace LuauEngine.Scene;

public sealed class CircleCollider2DComponent : Collider2DComponent
{
    public double Radius { get; set; } = 0.5;

    public override EngineComponent Clone()
    {
        CircleCollider2DComponent clone = new() { Radius = Radius };
        CopySharedFieldsTo(clone);
        return clone;
    }
}
