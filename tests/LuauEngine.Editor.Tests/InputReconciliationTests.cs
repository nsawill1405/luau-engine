using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class InputReconciliationTests
{
    private const int LastProcessedPort = 38201;
    private const int PerPeerAckPort = 38202;
    private const int DroppedInputPort = 38206;

    [Fact]
    public void LastProcessedInputAdvancesOnlyWhenCommandIsDequeued()
    {
        var world = SceneWorldFactory.CreateWorld(new SceneDocument());
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var replicationClient = new TransformReplicationClient(client);
        replicationHost.BindScene(world);
        host.Start(
            LastProcessedPort,
            "last-processed-input-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            LastProcessedPort,
            "last-processed-input-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);
        var peerId = host.PeerIds.Single();

        Assert.Null(replicationHost.GetLastProcessedInput(peerId));
        Assert.Null(replicationHost.GetLastProcessedInput(999));
        replicationClient.SendInput(Vector3.One);
        NetworkTestHelpers.PumpFor(host, client, 20);
        Assert.Null(replicationHost.GetLastProcessedInput(peerId));

        var appliedCount = 0;
        replicationHost.ApplyQueuedInputs(world, (_, _) => appliedCount++);

        Assert.Equal((uint)1, replicationHost.GetLastProcessedInput(peerId));
        Assert.Equal(0, appliedCount);

        replicationHost.ApplyQueuedInputs(world, (_, _) => appliedCount++);
        Assert.Equal((uint)1, replicationHost.GetLastProcessedInput(peerId));
        Assert.Equal(0, appliedCount);

        client.Stop();
        NetworkTestHelpers.PumpUntil(host, client, () => host.PeerIds.Count == 0);
        Assert.Null(replicationHost.GetLastProcessedInput(peerId));
    }


    [Fact]
    public void HostCountsInputDroppedFromFullPeerQueue()
    {
        var world = SceneWorldFactory.CreateWorld(new SceneDocument());
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var replicationClient = new TransformReplicationClient(client);
        replicationHost.BindScene(world);
        host.Start(
            DroppedInputPort,
            "dropped-input-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            DroppedInputPort,
            "dropped-input-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);

        for (var index = 0; index < 9; index++)
        {
            replicationClient.SendInput(Vector3.One);
            NetworkTestHelpers.PumpFor(host, client, 2);
        }

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => replicationHost.DroppedInputCount == 1);
        Assert.Equal(0, replicationHost.RejectedInputCount);
    }

    [Fact]
    public void EachClientReceivesItsOwnInputAckInSameSnapshotTick()
    {
        var world = SceneWorldFactory.CreateWorld(new SceneDocument());
        using var host = new NetworkHost();
        using var firstClient = new NetworkClient();
        using var secondClient = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var firstReplicationClient = new TransformReplicationClient(firstClient);
        var secondReplicationClient = new TransformReplicationClient(secondClient);
        firstReplicationClient.AttachWorld(SceneWorldFactory.CreateWorld(new SceneDocument()));
        secondReplicationClient.AttachWorld(SceneWorldFactory.CreateWorld(new SceneDocument()));
        replicationHost.BindScene(world);
        host.Start(
            PerPeerAckPort,
            "per-peer-ack-test",
            TransformReplicationMessages.ProtocolVersion);
        firstClient.Connect(
            "127.0.0.1",
            PerPeerAckPort,
            "per-peer-ack-test",
            TransformReplicationMessages.ProtocolVersion);
        secondClient.Connect(
            "127.0.0.1",
            PerPeerAckPort,
            "per-peer-ack-test",
            TransformReplicationMessages.ProtocolVersion);
        var clients = new[] { firstClient, secondClient };
        NetworkTestHelpers.PumpUntil(
            host,
            clients,
            () => firstClient.IsConnected &&
                secondClient.IsConnected &&
                host.PeerIds.Count == 2 &&
                firstReplicationClient.LocalPeerId != null &&
                secondReplicationClient.LocalPeerId != null);

        firstReplicationClient.SendInput(Vector3.One);
        secondReplicationClient.SendInput(Vector3.One);
        NetworkTestHelpers.PumpFor(host, firstClient, 10);
        NetworkTestHelpers.PumpFor(host, secondClient, 10);
        secondReplicationClient.SendInput(Vector3.One);
        NetworkTestHelpers.PumpFor(host, secondClient, 20);
        replicationHost.ApplyQueuedInputs(world, (_, _) => { });
        replicationHost.ApplyQueuedInputs(world, (_, _) => { });

        replicationHost.SendSnapshot(world, 10);

        NetworkTestHelpers.PumpUntil(
            host,
            clients,
            () => firstReplicationClient.LastAcknowledgedInput == 1 &&
                secondReplicationClient.LastAcknowledgedInput == 2);
        Assert.Equal((uint)10, firstReplicationClient.LatestTick);
        Assert.Equal((uint)10, secondReplicationClient.LatestTick);
    }
}
