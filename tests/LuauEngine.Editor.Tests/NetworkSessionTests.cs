using LiteNetLib;
using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class NetworkSessionTests
{
    [Fact]
    public void WrongKeyRejectsConnection()
    {
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        host.Start(
            0,
            "right-key",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            host.Port,
            "wrong-key",
            TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.LastDisconnectReason != null);

        Assert.Equal(NetworkDisconnectReason.Rejected, client.LastDisconnectReason);
        Assert.Equal(NetworkSessionState.Idle, client.State);
    }

    [Fact]
    public void WrongProtocolVersionRejectsBeforePeerConnects()
    {
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var peerConnectedCount = 0;
        host.PeerConnected += _ => peerConnectedCount++;
        host.Start(
            0,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect("127.0.0.1", host.Port, "session-key", 99);

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.LastDisconnectReason != null);

        Assert.Equal(NetworkDisconnectReason.ProtocolMismatch, client.LastDisconnectReason);
        Assert.Equal(0, peerConnectedCount);
        Assert.Empty(host.PeerIds);
    }

    [Fact]
    public void MissingHostReportsConnectionFailed()
    {
        using var client = new NetworkClient(new NetworkSettings(
            DisconnectTimeoutMs: 600,
            PingIntervalMs: 100,
            MaxConnectAttempts: 2,
            ReconnectDelayMs: 50));
        int unusedPort = TestPorts.ReserveUdpPort();
        client.Connect(
            "127.0.0.1",
            unusedPort,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);

        PumpClientUntil(client, () => client.LastDisconnectReason != null);

        Assert.Equal(NetworkDisconnectReason.ConnectionFailed, client.LastDisconnectReason);
        Assert.Equal(NetworkSessionState.Idle, client.State);
    }

    [Fact]
    public void KickReportsKickedToClientAndLocalStopOnHost()
    {
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        NetworkDisconnectReason? hostReason = null;
        host.PeerDisconnected += (_, reason) => hostReason = reason;
        host.Start(
            0,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            host.Port,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);

        host.Kick(host.PeerIds.Single());

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.LastDisconnectReason != null && hostReason != null);

        Assert.Equal(NetworkDisconnectReason.Kicked, client.LastDisconnectReason);
        Assert.Equal(NetworkDisconnectReason.LocalStop, hostReason);
    }

    [Fact]
    public void HostStopReportsHostShutdownToClient()
    {
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        host.Start(
            0,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            host.Port,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);

        host.Stop();

        PumpClientUntil(client, () => client.LastDisconnectReason != null);

        Assert.Equal(NetworkDisconnectReason.HostShutdown, client.LastDisconnectReason);
    }

    [Fact]
    public void TimeoutReasonMapsFromLiteNetLibDisconnectInfo()
    {
        var disconnectInfo = new DisconnectInfo
        {
            Reason = DisconnectReason.Timeout
        };

        Assert.Equal(
            NetworkDisconnectReason.Timeout,
            NetworkDisconnectMapper.Map(disconnectInfo));
    }

    [Fact]
    public void ClientStopReportsLocalStopAndReconnects()
    {
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var states = new List<NetworkSessionState>();
        client.StateChanged += state => states.Add(state);
        host.Start(
            0,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            host.Port,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);

        client.Stop();

        Assert.Equal(NetworkDisconnectReason.LocalStop, client.LastDisconnectReason);
        Assert.Equal(
            new[]
            {
                NetworkSessionState.Connecting,
                NetworkSessionState.Connected,
                NetworkSessionState.Idle
            },
            states);
        client.Connect(
            "127.0.0.1",
            host.Port,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);

        Assert.Equal(NetworkSessionState.Connected, client.State);
    }

    [Fact]
    public void RoundTripTimeIsAvailableWhileConnectedAndClearsOnDisconnect()
    {
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        host.Start(
            0,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            host.Port,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);

        NetworkTestHelpers.PumpFor(host, client, 10);

        Assert.NotNull(client.RoundTripTimeMs);
        Assert.NotNull(host.GetRoundTripTimeMs(host.PeerIds.Single()));

        client.Stop();

        Assert.Null(client.RoundTripTimeMs);
    }

    [Fact]
    public void SessionReadyRequiresWelcomeAndManifestAndResetsOnDisconnect()
    {
        var scene = new SceneDocument();
        var sceneObject = scene.CreateObject("Replicated");
        sceneObject.AddComponent(new TransformComponent());
        sceneObject.AddComponent(new NetworkReplicationComponent());
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var clientWorld = SceneWorldFactory.CreateWorld(scene);
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var replicationClient = new TransformReplicationClient(client);
        var readyCount = 0;
        replicationClient.SessionReady += () => readyCount++;
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(
            0,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);

        Assert.False(replicationClient.IsSessionReady);
        client.Connect(
            "127.0.0.1",
            host.Port,
            "session-key",
            TransformReplicationMessages.ProtocolVersion);

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => client.IsConnected && host.PeerIds.Count == 1 && replicationClient.IsSessionReady);

        Assert.Equal(1, readyCount);

        NetworkTestHelpers.PumpFor(host, client, 5);

        Assert.Equal(1, readyCount);

        client.Stop();

        Assert.False(replicationClient.IsSessionReady);
    }

    [Fact]
    public void NetworkSettingsRejectInvalidValues()
    {

        Assert.Throws<ArgumentOutOfRangeException>(() => new NetworkSettings(0, 100, 2, 50));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NetworkSettings(600, 0, 2, 50));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NetworkSettings(600, 100, 0, 50));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NetworkSettings(600, 100, 2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NetworkSettings(100, 100, 2, 50));
    }
    private static void PumpClientUntil(NetworkClient client, Func<bool> completed)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (!completed() && DateTime.UtcNow < deadline)
        {
            client.Poll();
            Thread.Sleep(5);
        }

        Assert.True(completed(), "Timed out waiting for client network state.");
    }
}
