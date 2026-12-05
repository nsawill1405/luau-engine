using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed record NetworkEntityManifest(
    IReadOnlyList<NetworkEntityBinding> SceneBindings,
    IReadOnlyList<NetworkSpawnEntry> SpawnedEntities,
    IReadOnlyList<SceneObjectId> DestroyedSceneObjects);
