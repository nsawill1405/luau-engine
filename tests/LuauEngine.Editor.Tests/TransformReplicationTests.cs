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
        var bindings = new[] { new NetworkEntityBinding(7, objectId, null) };
        var manifest = new NetworkEntityManifest(
            bindings,
            Array.Empty<NetworkSpawnEntry>(),
            Array.Empty<SceneObjectId>());
        var manifestPayload = EntityManifestMessages.WriteEntityManifest(manifest);
        var roundTrippedManifest = EntityManifestMessages.ReadEntityManifest(manifestPayload);
        var binding = Assert.Single(roundTrippedManifest.SceneBindings);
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
        var snapshotPayload = TransformSnapshotMessages.WriteSnapshot(42, 9, entries);
        var snapshot = TransformSnapshotMessages.ReadSnapshot(snapshotPayload);
        var roundTrippedEntries = snapshot.Entries;
        var entry = Assert.Single(roundTrippedEntries);
        Assert.Equal((uint)42, snapshot.Tick);
        Assert.Equal((uint)9, snapshot.LastProcessedInputSequence);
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

        host.Start(
            port,
            "replication-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            port,
            "replication-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => clientWorld.Query<NetworkIdentityComponent>().Any());

        var hostEntity = hostWorld.Query<NetworkIdentityComponent>().Single().Entity;
        var hostTransform = hostWorld.GetComponent<TransformComponent>(hostEntity);
        hostTransform.Position = new Vector3(4.0, 5.0, 6.0);
        replicationHost.SendSnapshot(hostWorld, 1);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.LatestTick == 1);

        var clientEntity = clientWorld.Query<NetworkIdentityComponent>().Single().Entity;
        var clientTransform = clientWorld.GetComponent<TransformComponent>(clientEntity);
        Assert.Equal(6.0, clientTransform.Position.Z, precision: 5);
    }
}
