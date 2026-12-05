using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed record NetworkSpawnEntry(
    uint NetworkId,
    string SpawnKey,
    int? OwnerPeerId,
    Vector3 Position,
    Vector3 RotationDegrees,
    Vector3 Scale);
