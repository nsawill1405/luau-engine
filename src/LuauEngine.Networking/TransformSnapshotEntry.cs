using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed record TransformSnapshotEntry(
    uint NetworkId,
    Vector3 Position,
    Vector3 RotationDegrees,
    Vector3 Scale);
