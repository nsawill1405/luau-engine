namespace LuauEngine.Scene;

public sealed class CapsuleColliderComponent : ColliderComponent
{
    public double Radius { get; set; } = 0.5;

    public double Length { get; set; } = 1.0;

    public override EngineComponent Clone()
    {
        CapsuleColliderComponent clone = new() { Radius = Radius, Length = Length };
        CopySharedFieldsTo(clone);
        return clone;
    }
}
