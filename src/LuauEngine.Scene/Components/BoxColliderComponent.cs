namespace LuauEngine.Scene;

public sealed class BoxColliderComponent : ColliderComponent
{
    public Vector3 Size { get; set; } = Vector3.One;

    public override EngineComponent Clone()
    {
        BoxColliderComponent clone = new() { Size = Size };
        CopySharedFieldsTo(clone);
        return clone;
    }
}
