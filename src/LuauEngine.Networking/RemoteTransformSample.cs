using LuauEngine.Scene;

namespace LuauEngine.Networking;

internal sealed record RemoteTransformSample(
    uint Tick,
    Vector3 Position,
    Vector3 RotationDegrees,
    Vector3 Scale);
