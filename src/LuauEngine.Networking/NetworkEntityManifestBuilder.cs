using LuauEngine.Scene;

namespace LuauEngine.Networking;

internal static class NetworkEntityManifestBuilder
{
    public static NetworkEntityManifest Build(
        EcsWorld world,
        IReadOnlyCollection<SceneObjectId> destroyedSceneObjects)
    {
        var sceneBindings = BuildSceneBindings(world);
        var spawnedEntities = BuildSpawnedEntities(world);
        return new NetworkEntityManifest(
            sceneBindings,
            spawnedEntities,
            destroyedSceneObjects.ToList());
    }

    private static List<NetworkEntityBinding> BuildSceneBindings(EcsWorld world)
    {
        var bindings = new List<NetworkEntityBinding>();
        foreach (var (entity, reference) in world.Query<SceneObjectReferenceComponent>())
        {
            if (!world.TryGetComponent(entity, out TransformComponent? _) ||
                !world.TryGetComponent(entity, out NetworkReplicationComponent? replication) ||
                !replication.ReplicateTransform ||
                !world.TryGetComponent(entity, out NetworkIdentityComponent? identity))
            {
                continue;
            }

            bindings.Add(new NetworkEntityBinding(
                identity.NetworkId.Value,
                reference.SceneObjectId,
                identity.OwnerPeerId));
        }

        return bindings.OrderBy(binding => binding.NetworkId).ToList();
    }

    private static List<NetworkSpawnEntry> BuildSpawnedEntities(EcsWorld world)
    {
        var entries = new List<NetworkSpawnEntry>();
        foreach (var (entity, spawn) in world.Query<NetworkSpawnComponent>())
        {
            if (!world.TryGetComponent(entity, out NetworkIdentityComponent? identity) ||
                !world.TryGetComponent(entity, out TransformComponent? transform))
            {
                continue;
            }

            entries.Add(new NetworkSpawnEntry(
                identity.NetworkId.Value,
                spawn.SpawnKey,
                identity.OwnerPeerId,
                transform.Position,
                transform.RotationDegrees,
                transform.Scale));
        }

        return entries.OrderBy(entry => entry.NetworkId).ToList();
    }
}
