namespace LuauEngine.Networking;

// covers direct and introducer endpoints; the successor reuses the old session's settings and keys
public sealed class LiteNetLibMigrationTransportFactory : IMigrationTransportFactory
{
    private readonly NetworkClient _client;

    public LiteNetLibMigrationTransportFactory(NetworkClient client)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
    }

    public NetworkSettings Settings => _client.Settings;

    public INetworkHostTransport? StartHost(NetworkEndpoint ownEndpoint)
    {
        ArgumentNullException.ThrowIfNull(ownEndpoint);
        var isLiteNetLibEndpoint = ownEndpoint.Kind is NetworkEndpointKind.Direct or NetworkEndpointKind.Introducer;
        if (!isLiteNetLibEndpoint || Settings.MigrationListenPort is not { } port)
        {
            return null;
        }

        var host = new NetworkHost(Settings);
        try
        {
            host.Start(port, _client.ConnectionKey, _client.ProtocolVersion);
            if (ownEndpoint.Kind == NetworkEndpointKind.Introducer)
            {
                // same join code means the same room id, so members asking the introducer find us
                host.RegisterWithIntroducer(ownEndpoint.Host, ownEndpoint.Port);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.Net.Sockets.SocketException)
        {
            host.Dispose();
            return null;
        }

        return host;
    }

    public void ReconnectAsMember(INetworkClientTransport client, NetworkEndpoint candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var networkClient = RequireOwnClient(client);
        if (candidate.Kind == NetworkEndpointKind.Direct)
        {
            networkClient.ReconnectAsMember(candidate.Host, candidate.Port);
            return;
        }

        if (candidate.Kind == NetworkEndpointKind.Introducer)
        {
            networkClient.ReconnectThroughIntroducerAsMember(candidate.Host, candidate.Port);
        }
    }

    public void CancelAttempt(INetworkClientTransport client)
    {
        RequireOwnClient(client).Stop();
    }

    public void ReportMigrationFailed(INetworkClientTransport client)
    {
        RequireOwnClient(client).ReportMigrationFailed();
    }

    private NetworkClient RequireOwnClient(INetworkClientTransport client)
    {
        if (!ReferenceEquals(client, _client))
        {
            throw new ArgumentException("This factory only drives the client it was made for.", nameof(client));
        }

        return _client;
    }
}
