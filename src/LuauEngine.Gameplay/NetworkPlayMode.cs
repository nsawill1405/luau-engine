using LuauEngine.Networking;

namespace LuauEngine.Gameplay;

public enum NetworkPlayMode
{
    Offline = 0,
    Host = 1,
    Client = 2,
}

// everything needed to start a networked play session; join codes are required because
// editor sessions always run the encrypted transport
public sealed record NetworkPlayOptions(
    NetworkPlayMode Mode,
    int Port,
    JoinCode JoinCode,
    string Address = "127.0.0.1",
    NetworkPlayerTemplate? PlayerTemplate = null,
    int? MigrationListenPort = null,
    NetworkSettings? SettingsOverride = null)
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

    // tests use this to shrink the wall-clock network timers so migrations settle fast
    public NetworkPlayOptions WithSettings(NetworkSettings settings)
    {
        return this with { SettingsOverride = settings };
    }
}
