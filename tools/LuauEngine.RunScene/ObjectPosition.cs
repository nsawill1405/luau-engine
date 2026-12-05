using LuauEngine.Scene;

namespace LuauEngine.RunScene;

// Position is the transform's own position, which is relative to the parent for child objects
public sealed record ObjectPosition(string Name, Vector3 Position);
