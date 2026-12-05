using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SnapshotBandwidthTests
{
    private const int LargeSnapshotPort = 38128;

    [Fact]
    public void LargeSnapshotReplicatesAllEntityPositions()
    {
        const int entityCount = 200;
        var scene = new SceneDocument();
        for (var index = 0; index < entityCount; index++)
        {
            var sceneObject = scene.CreateObject($"Replicated{index}");
            sceneObject.AddComponent(new TransformComponent());
            sceneObject.AddComponent(new NetworkReplicationComponent());
        }

        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var clientWorld = SceneWorldFactory.CreateWorld(scene);
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var replicationClient = new TransformReplicationClient(client);
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(
            LargeSnapshotPort,
            "large-snapshot-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            LargeSnapshotPort,
            "large-snapshot-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => clientWorld.Query<NetworkIdentityComponent>().Count() == entityCount);

        var position = 1.0;
        foreach (var (_, transform) in hostWorld.Query<TransformComponent>())
        {
            transform.Position = new Vector3(position, 0.0, 0.0);
            position += 1.0;
        }

        replicationHost.SendSnapshot(hostWorld, 1);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => clientWorld.Query<TransformComponent>()
                .Count(entry => entry.Component.Position.X != 0.0) == entityCount);

        Assert.Equal(
            entityCount,
            clientWorld.Query<TransformComponent>().Count(entry => entry.Component.Position.X != 0.0));
    }

    [Fact]
    public void MaxSequencedPayloadSizePayloadSendsWithoutThrowing()
    {
        const int port = 38130;
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        byte[]? receivedPayload = null;
        client.MessageReceived += payload => receivedPayload = payload;
        host.Start(
            port,
            "max-sequenced-payload-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            port,
            "max-sequenced-payload-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);
        var maxPayloadBytes = host.GetMaxSequencedPayloadSize(host.PeerIds.Single());
        var payload = new byte[maxPayloadBytes];

        host.SendSequenced(host.PeerIds.Single(), payload);

        NetworkTestHelpers.PumpUntil(host, client, () => receivedPayload != null);
        Assert.Equal(maxPayloadBytes, receivedPayload!.Length);
    }

}
