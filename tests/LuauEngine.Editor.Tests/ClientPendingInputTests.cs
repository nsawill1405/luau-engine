using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ClientPendingInputTests
{
    private const int PendingAckPort = 38203;
    private const int FutureAckPort = 38204;
    private const int PendingCapPort = 38205;

    [Fact]
    public void PendingInputsShrinkAfterSnapshotAck()
    {
        var world = SceneWorldFactory.CreateWorld(new SceneDocument());
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var replicationClient = new TransformReplicationClient(client);
        replicationHost.BindScene(world);
        host.Start(
            PendingAckPort,
            "pending-input-ack-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            PendingAckPort,
            "pending-input-ack-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);

        replicationClient.SendInput(Vector3.One);
        NetworkTestHelpers.PumpFor(host, client, 10);
        replicationClient.SendInput(Vector3.One);
        NetworkTestHelpers.PumpFor(host, client, 10);
        Assert.Equal(2, replicationClient.PendingInputs.Count);
        replicationHost.ApplyQueuedInputs(world, (_, _) => { });

        replicationHost.SendSnapshot(world, 1);

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => replicationClient.LastAcknowledgedInput == 1);
        var pendingCommand = Assert.Single(replicationClient.PendingInputs);
        Assert.Equal((uint)2, pendingCommand.Sequence);
    }

    [Fact]
    public void FutureAckDoesNotAdvancePastHighestSentInput()
    {
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationClient = new TransformReplicationClient(client);
        replicationClient.AttachWorld(SceneWorldFactory.CreateWorld(new SceneDocument()));
        host.Start(
            FutureAckPort,
            "future-ack-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            FutureAckPort,
            "future-ack-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);
        replicationClient.SendInput(Vector3.One);
        var peerId = host.PeerIds.Single();
        var snapshot = TransformSnapshotMessages.WriteSnapshot(
            1,
            99,
            Array.Empty<TransformSnapshotEntry>());

        host.SendSequenced(peerId, snapshot);

        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => replicationClient.LatestTick == 1);
        Assert.Null(replicationClient.LastAcknowledgedInput);
        var pendingCommand = Assert.Single(replicationClient.PendingInputs);
        Assert.Equal((uint)1, pendingCommand.Sequence);
    }

    [Fact]
    public void PendingInputsAreCappedAt128AndClearedOnDisconnect()
    {
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationClient = new TransformReplicationClient(client);
        host.Start(
            PendingCapPort,
            "pending-input-cap-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            PendingCapPort,
            "pending-input-cap-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);

        for (var index = 0; index < 129; index++)
        {
            replicationClient.SendInput(Vector3.Zero);
        }

        Assert.Equal(128, replicationClient.PendingInputs.Count);
        Assert.Equal((uint)2, replicationClient.PendingInputs[0].Sequence);
        Assert.Equal((uint)129, replicationClient.PendingInputs[^1].Sequence);

        client.Stop();

        Assert.Empty(replicationClient.PendingInputs);
        Assert.Null(replicationClient.LastAcknowledgedInput);
    }
}
