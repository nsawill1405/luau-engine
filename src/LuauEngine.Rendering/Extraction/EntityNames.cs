using LuauEngine.Scene;

namespace LuauEngine.Rendering;

internal static class EntityNames
{
    // runtime-spawned entities may have no NameComponent, so warnings fall back to the entity id
    public static string Of(EcsWorld world, Entity entity)
    {
        if (world.TryGetComponent(entity, out NameComponent? name))
        {
            return name.Value;
        }

        return "Entity " + entity.Id;
    }
}
