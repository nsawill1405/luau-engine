using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed record ClientInputCommand(uint Sequence, Vector3 Movement);
