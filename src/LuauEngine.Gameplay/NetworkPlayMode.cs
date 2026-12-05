using LuauEngine.Networking;
using LuauEngine.Networking.Steam;

namespace LuauEngine.Gameplay;

public enum NetworkPlayMode
{
    Offline = 0,
    Host = 1,
    Client = 2,
}

// everything needed to start a networked play session; direct sessions need a join code because
// editor sessions always run the encrypted transport, while Steam relays and encrypts on its own
public sealed record NetworkPlayOptions(
    NetworkPlayMode Mode,
    int Port,
    JoinCode? JoinCode,
    string Address = "127.0.0.1",
    NetworkPlayerTemplate? PlayerTemplate = null,
    int? MigrationListenPort = null,
    NetworkSettings? SettingsOverride = null,
    NetworkTransportKind Transport = NetworkTransportKind.Direct,
    SteamPlayOptions? Steam = null)
{
    public const int DefaultPort = 7780;

    public static NetworkPlayOptions Host(int port, JoinCode joinCode, NetworkPlayerTemplate? playerTemplate)
    {
        return new NetworkPlayOptions(NetworkPlayMode.Host, port, joinCode, PlayerTemplate: playerTemplate);
    }

    public static NetworkPlayOptions Client(
        string address,
        int port,
        JoinCode joinCode,
        NetworkPlayerTemplate? playerTemplate,
        int? migrationListenPort = null)
    {
        return new NetworkPlayOptions(
            NetworkPlayMode.Client, port, joinCode, address, playerTemplate, migrationListenPort);
    }

    public static NetworkPlayOptions SteamHost(
        SteamPlatform platform, SteamLobbyOptions lobby, NetworkPlayerTemplate? playerTemplate)
    {
        SteamPlayOptions steam = new(platform, Lobby: lobby);
        return new NetworkPlayOptions(
            NetworkPlayMode.Host,
            0,
            null,
            PlayerTemplate: playerTemplate,
            Transport: NetworkTransportKind.Steam,
            Steam: steam);
    }

    public static NetworkPlayOptions SteamClient(
        SteamPlatform platform, ulong lobbyId, NetworkPlayerTemplate? playerTemplate, bool canBecomeHost = true)
    {
        SteamPlayOptions steam = new(platform, lobbyId, CanBecomeHost: canBecomeHost);
        return new NetworkPlayOptions(
            NetworkPlayMode.Client,
            0,
            null,
            PlayerTemplate: playerTemplate,
            Transport: NetworkTransportKind.Steam,
            Steam: steam);
    }

    // tests use this to shrink the wall-clock network timers so migrations settle fast
    public NetworkPlayOptions WithSettings(NetworkSettings settings)
    {
        return this with { SettingsOverride = settings };
    }
}
