using LuauEngine.Networking;
using LuauEngine.Networking.Steam;

namespace LuauEngine.Gameplay;

// picks the transports for a network session: liteNetLib with a join code, or a Steam lobby over P2P
public sealed partial class PlaySession
{
    // steam's first relay route can take a few seconds, so its sessions wait longer before giving up
    private const int SteamDisconnectTimeoutMs = 10000;

    private NetworkHost? directHost;
    private NetworkClient? directClient;
    private SteamLobbyClient? steamClient;

    public NetworkTransportKind NetworkTransport => networkOptions?.Transport ?? NetworkTransportKind.Direct;

    // the Steam lobby this session hosts or sits in; zero for direct sessions and until Steam answers
    public ulong SteamLobbyId
    {
        get
        {
            if (hostTransport is SteamLobbyHost lobbyHost)
            {
                return lobbyHost.LobbyId;
            }

            return steamClient?.LobbyId ?? 0;
        }
    }

    private static NetworkSettings CreateNetworkSettings(NetworkPlayOptions network)
    {
        if (network.Transport == NetworkTransportKind.Steam)
        {
            return network.SettingsOverride ?? new NetworkSettings(DisconnectTimeoutMs: SteamDisconnectTimeoutMs);
        }

        if (network.JoinCode is null)
        {
            throw new InvalidOperationException("Direct network sessions need a join code.");
        }

        int? migrationPort = network.Mode == NetworkPlayMode.Client ? network.MigrationListenPort : null;
        return network.SettingsOverride is { } custom
            ? custom with { JoinCode = network.JoinCode, MigrationListenPort = migrationPort }
            : new NetworkSettings { JoinCode = network.JoinCode, MigrationListenPort = migrationPort };
    }

    private static SteamPlayOptions RequireSteam(NetworkPlayOptions network)
    {
        return network.Steam ?? throw new InvalidOperationException("Steam network sessions need Steam options.");
    }

    private INetworkHostTransport CreateHostTransport(
        NetworkPlayOptions network, NetworkSettings settings, Action<ScriptLogEntry> scriptLog)
    {
        if (network.Transport != NetworkTransportKind.Steam)
        {
            directHost = new NetworkHost(settings);
            return directHost;
        }

        SteamPlayOptions steam = RequireSteam(network);
        SteamLobbyHost lobbyHost = new(steam.Platform, steam.LobbyOrDefault);
        lobbyHost.LobbyFailed += reason =>
            scriptLog(new ScriptLogEntry(ScriptLogLevel.Error, reason, null, null, 0, 0));
        return lobbyHost;
    }

    private INetworkClientTransport CreateClientTransport(NetworkPlayOptions network, NetworkSettings settings)
    {
        if (network.Transport != NetworkTransportKind.Steam)
        {
            directClient = new NetworkClient(settings);
            return directClient;
        }

        SteamPlayOptions steam = RequireSteam(network);
        steamClient = new SteamLobbyClient(steam.Platform, settings, steam.CanBecomeHost);
        return steamClient;
    }

    // steam members always follow a migration because the lobby already says how to reach each successor
    private static bool WantsMigration(NetworkPlayOptions network)
    {
        return network.Transport == NetworkTransportKind.Steam || network.MigrationListenPort is not null;
    }

    private IMigrationTransportFactory CreateMigrationFactory(NetworkPlayOptions network)
    {
        if (steamClient is not null)
        {
            SteamPlayOptions steam = RequireSteam(network);
            return new SteamMigrationTransportFactory(steam.Platform, steamClient, steam.LobbyOrDefault);
        }

        return new LiteNetLibMigrationTransportFactory(directClient!);
    }

    private void StartHostTransport(NetworkPlayOptions network)
    {
        int protocolVersion = TransformReplicationMessages.ProtocolVersion;
        if (hostTransport is SteamLobbyHost lobbyHost)
        {
            lobbyHost.Start(protocolVersion);
            return;
        }

        directHost!.Start(network.Port, NetworkConnectionKey, protocolVersion);
    }

    private void StartClientTransport(NetworkPlayOptions network)
    {
        int protocolVersion = TransformReplicationMessages.ProtocolVersion;
        if (steamClient is not null)
        {
            steamClient.JoinLobby(RequireSteam(network).LobbyId, protocolVersion);
            return;
        }

        directClient!.Connect(network.Address, network.Port, NetworkConnectionKey, protocolVersion);
    }
}
