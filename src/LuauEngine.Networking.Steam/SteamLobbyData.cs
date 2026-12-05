using System.Globalization;

namespace LuauEngine.Networking.Steam;

// lobby metadata the host writes so joiners can check they found an engine session they can talk to
internal static class SteamLobbyData
{
    public const string EngineKey = "engine";
    public const string EngineMarker = "luau-engine";
    public const string ProtocolKey = "protocol";
    public const string SceneKey = "scene";

    public static void Write(ISteamBackend backend, ulong lobbyId, int protocolVersion, string sceneName)
    {
        backend.SetLobbyData(lobbyId, EngineKey, EngineMarker);
        backend.SetLobbyData(lobbyId, ProtocolKey, protocolVersion.ToString(CultureInfo.InvariantCulture));
        backend.SetLobbyData(lobbyId, SceneKey, sceneName);
    }

    // null means the lobby fits; otherwise the reason the join has to stop
    public static NetworkDisconnectReason? Check(ISteamBackend backend, ulong lobbyId, int protocolVersion)
    {
        if (backend.GetLobbyData(lobbyId, EngineKey) != EngineMarker)
        {
            return NetworkDisconnectReason.Rejected;
        }

        var protocolText = backend.GetLobbyData(lobbyId, ProtocolKey);
        var expected = protocolVersion.ToString(CultureInfo.InvariantCulture);
        return protocolText == expected ? null : NetworkDisconnectReason.ProtocolMismatch;
    }
}
