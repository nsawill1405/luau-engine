namespace LuauEngine.Scene;

public sealed class BoxCollider2DComponent : Collider2DComponent
{
    public Vector2 Size { get; set; } = Vector2.One;

    public override EngineComponent Clone()
    {
        BoxCollider2DComponent clone = new() { Size = Size };
        CopySharedFieldsTo(clone);
        return clone;
    }
}
