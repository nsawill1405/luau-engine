using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class TransformReplicationTests
{
    [Fact]
    public void ReplicationMessagesRoundTrip()
    {
        var objectId = SceneObjectId.New();
        var bindings = new[] { new NetworkEntityBinding(7, objectId) };
        var bindingPayload = TransformReplicationMessages.WriteSceneBinding(bindings);
        var binding = Assert.Single(TransformReplicationMessages.ReadSceneBinding(bindingPayload));
        Assert.Equal((uint)7, binding.NetworkId);
        Assert.Equal(objectId, binding.SceneObjectId);

        var entries = new[]
        {
            new TransformSnapshotEntry(
                7,
                new Vector3(1.0, 2.0, 3.0),
                new Vector3(10.0, 20.0, 30.0),
                Vector3.One)
        };
        var snapshotPayload = TransformReplicationMessages.WriteSnapshot(42, entries);
        var (tick, roundTrippedEntries) = TransformReplicationMessages.ReadSnapshot(snapshotPayload);
        var entry = Assert.Single(roundTrippedEntries);
        Assert.Equal((uint)42, tick);
        Assert.Equal(3.0, entry.Position.Z, precision: 5);
        Assert.Equal(20.0, entry.RotationDegrees.Y, precision: 5);
    }

    [Fact]
    public void HostReplicatesTransformSnapshotToClient()
    {
        const int port = 38118;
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
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);

        host.Start(port, "replication-test");
        client.Connect("127.0.0.1", port, "replication-test");
        PumpUntil(host, client, () => clientWorld.Query<NetworkIdentityComponent>().Any());

        var hostEntity = hostWorld.Query<NetworkIdentityComponent>().Single().Entity;
        var hostTransform = hostWorld.GetComponent<TransformComponent>(hostEntity);
        hostTransform.Position = new Vector3(4.0, 5.0, 6.0);
        replicationHost.SendSnapshot(hostWorld, 1);
        PumpUntil(host, client, () => replicationClient.LatestTick == 1);

        var clientEntity = clientWorld.Query<NetworkIdentityComponent>().Single().Entity;
        var clientTransform = clientWorld.GetComponent<TransformComponent>(clientEntity);
        Assert.Equal(6.0, clientTransform.Position.Z, precision: 5);
    }

    private static void PumpUntil(NetworkHost host, NetworkClient client, Func<bool> completed)
    {
        var deadline = DateTime.UtcNow.AddSeconds(3);
        while (!completed() && DateTime.UtcNow < deadline)
        {
            host.Poll();
            client.Poll();
            Thread.Sleep(5);
        }

        Assert.True(completed(), "Timed out waiting for network replication.");
    }
}
