using LuauEngine.Networking.Steam;

namespace LuauEngine.Gameplay;

public enum NetworkTransportKind
{
    Direct = 0,
    Steam = 1,
}

// steam hosts create a lobby from Lobby; steam clients join LobbyId and offer to host after a migration
public sealed record SteamPlayOptions(
    SteamPlatform Platform,
    ulong LobbyId = 0,
    SteamLobbyOptions? Lobby = null,
    bool CanBecomeHost = true)
{
    public SteamLobbyOptions LobbyOrDefault => Lobby ?? new SteamLobbyOptions();
}
