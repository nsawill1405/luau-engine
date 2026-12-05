namespace LuauEngine.Scene;

public sealed class SphereColliderComponent : ColliderComponent
{
    public double Radius { get; set; } = 0.5;

    public override EngineComponent Clone()
    {
        SphereColliderComponent clone = new() { Radius = Radius };
        CopySharedFieldsTo(clone);
        return clone;
    }
}
