namespace LuauEngine.Scene;

public readonly record struct SceneObjectId(Guid Value)
{
    public static SceneObjectId New()
    {
        return new SceneObjectId(Guid.NewGuid());
    }
}
