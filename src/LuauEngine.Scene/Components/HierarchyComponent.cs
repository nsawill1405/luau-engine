namespace LuauEngine.Scene;

public sealed class HierarchyComponent : EngineComponent
{
    public HierarchyComponent(Entity parent)
    {
        Parent = parent;
    }

    public Entity Parent { get; set; }

    public override EngineComponent Clone()
    {
        return new HierarchyComponent(Parent);
    }
}
