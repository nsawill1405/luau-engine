namespace LuauEngine.Networking.Steam;

// successors are Steam ids in the same lobby; plan order picks the host even when Steam picked another owner
public sealed class SteamMigrationTransportFactory : IMigrationTransportFactory
{
    private readonly SteamPlatform _platform;
    private readonly SteamLobbyClient _client;
    private readonly SteamLobbyOptions _lobbyOptions;

    public SteamMigrationTransportFactory(
        SteamPlatform platform,
        SteamLobbyClient client,
        SteamLobbyOptions lobbyOptions)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(lobbyOptions);
        _platform = platform;
        _client = client;
        _lobbyOptions = lobbyOptions;
    }

    public NetworkSettings Settings => _client.Settings;

    public INetworkHostTransport? StartHost(NetworkEndpoint ownEndpoint)
    {
        ArgumentNullException.ThrowIfNull(ownEndpoint);
        var isOwnSteamEndpoint = ownEndpoint.Kind == NetworkEndpointKind.Steam &&
            _platform.IsAvailable &&
            ownEndpoint.SteamId == _platform.LocalSteamId;
        if (!isOwnSteamEndpoint || _client.LobbyId == 0)
        {
            return null;
        }

        var host = new SteamLobbyHost(_platform, _lobbyOptions);
        host.StartAsSuccessor(_client.LobbyId, _client.ProtocolVersion);
        _client.ReleaseLobbyToHost();
        return host;
    }

    public void ReconnectAsMember(INetworkClientTransport client, NetworkEndpoint candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var steamClient = RequireOwnClient(client);
        if (candidate.Kind == NetworkEndpointKind.Steam && steamClient.LobbyId != 0)
        {
            steamClient.ReconnectAsMember(candidate.SteamId);
        }
    }

    public void CancelAttempt(INetworkClientTransport client)
    {
        RequireOwnClient(client).CancelMemberAttempt();
    }

    public void ReportMigrationFailed(INetworkClientTransport client)
    {
        RequireOwnClient(client).ReportMigrationFailed();
    }

    private SteamLobbyClient RequireOwnClient(INetworkClientTransport client)
    {
        if (!ReferenceEquals(client, _client))
        {
            throw new ArgumentException("This factory only drives the client it was made for.", nameof(client));
        }

        return _client;
    }
}
