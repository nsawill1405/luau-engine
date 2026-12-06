using LuauEngine.Scene;

namespace LuauEngine.Gameplay;

// tells a host which physics systems a world needs, so a 2D scene does not pay for a 3D world and the reverse
public static class ScenePhysicsKinds
{
    public static bool Has3D(EcsWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        bool hasRigidbody = world.Query<RigidbodyComponent>().Any();
        bool hasBox = world.Query<BoxColliderComponent>().Any();
        bool hasSphere = world.Query<SphereColliderComponent>().Any();
        bool hasCapsule = world.Query<CapsuleColliderComponent>().Any();
        return hasRigidbody || hasBox || hasSphere || hasCapsule;
    }

    public static bool Has2D(EcsWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        bool hasRigidbody = world.Query<Rigidbody2DComponent>().Any();
        bool hasBox = world.Query<BoxCollider2DComponent>().Any();
        bool hasCircle = world.Query<CircleCollider2DComponent>().Any();
        bool hasTilemap = world.Query<TilemapComponent>().Any(pair => pair.Component.CollisionEnabled);
        return hasRigidbody || hasBox || hasCircle || hasTilemap;
    }
}
