using LuauEngine.Scene;

namespace LuauEngine.Gameplay;

public static class SceneScripting
{
    public static bool HasScripts(EcsWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return world.Query<ScriptComponent>().Any();
    }
}
