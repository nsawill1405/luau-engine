using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed record NetworkEntityBinding(uint NetworkId, SceneObjectId SceneObjectId, int? OwnerPeerId);
