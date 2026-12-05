using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SnapshotFilteringTests
{
    private const int ChangedSnapshotPort = 38131;
    private const int JoinKeyframePort = 38132;

    [Fact]
    public void NonKeyframeSnapshotSendsOnlyChangedEntityAndClientReceivesMove()
    {
        var scene = CreateSceneWithReplicatedEntities(2);
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var clientWorld = SceneWorldFactory.CreateWorld(scene);
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(
            host,
            new NetworkSpawnRegistry(),
            new SnapshotSettings(RedundantSnapshots: 1));
        var replicationClient = new TransformReplicationClient(client);
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(
            ChangedSnapshotPort,
            "changed-snapshot-test",
            TransformReplicationMessages.ProtocolVersion);
        client.Connect(
            "127.0.0.1",
            ChangedSnapshotPort,
            "changed-snapshot-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(
            host,
            client,
            () => clientWorld.Query<NetworkIdentityComponent>().Count() == 2);
        replicationHost.SendSnapshot(hostWorld, 1);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.LatestTick == 1);
        var hostEntry = hostWorld.Query<NetworkIdentityComponent>()
            .OrderBy(entry => entry.Component.NetworkId.Value)
            .First();
        var hostTransform = hostWorld.GetComponent<TransformComponent>(hostEntry.Entity);
        hostTransform.Position = new Vector3(5.0, 0.0, 0.0);

        replicationHost.SendSnapshot(hostWorld, 2);

        Assert.False(replicationHost.LastSnapshotStats.IsKeyframe);
        Assert.Equal(1, replicationHost.LastSnapshotStats.EntityCount);
        Assert.Equal(1, replicationHost.LastSnapshotStats.PacketCount);
        Assert.Equal(54, replicationHost.LastSnapshotStats.ByteCount);
        NetworkTestHelpers.PumpUntil(host, client, () => replicationClient.LatestTick == 2);
        var sceneObjectId = hostWorld.GetComponent<SceneObjectReferenceComponent>(hostEntry.Entity).SceneObjectId;
        var clientEntity = clientWorld.Query<SceneObjectReferenceComponent>()
            .Single(entry => entry.Component.SceneObjectId == sceneObjectId)
            .Entity;
        var clientTransform = clientWorld.GetComponent<TransformComponent>(clientEntity);
        Assert.Equal(5.0, clientTransform.Position.X, precision: 5);
    }

    [Fact]
    public void KeyframeIntervalIncludesAllEntries()
    {
        var scene = CreateSceneWithReplicatedEntities(2);
        var world = SceneWorldFactory.CreateWorld(scene);
        using var host = new NetworkHost();
        var replicationHost = new TransformReplicationHost(
            host,
            new NetworkSpawnRegistry(),
            new SnapshotSettings(TicksPerSnapshot: 1, SnapshotsPerKeyframe: 2, RedundantSnapshots: 1));
        replicationHost.BindScene(world);

        replicationHost.SendSnapshot(world, 1);
        Assert.True(replicationHost.LastSnapshotStats.IsKeyframe);
        Assert.Equal(2, replicationHost.LastSnapshotStats.EntityCount);

        replicationHost.SendSnapshot(world, 2);
        Assert.True(replicationHost.LastSnapshotStats.IsKeyframe);
        Assert.Equal(2, replicationHost.LastSnapshotStats.EntityCount);

        replicationHost.SendSnapshot(world, 3);
        Assert.False(replicationHost.LastSnapshotStats.IsKeyframe);
        Assert.Equal(0, replicationHost.LastSnapshotStats.EntityCount);
    }

    [Fact]
    public void PeerJoinForcesNextSnapshotToBeKeyframe()
    {
        var scene = CreateSceneWithReplicatedEntities(1);
        var hostWorld = SceneWorldFactory.CreateWorld(scene);
        var clientWorld = SceneWorldFactory.CreateWorld(scene);
        using var host = new NetworkHost();
        using var client = new NetworkClient();
        var replicationHost = new TransformReplicationHost(host);
        var replicationClient = new TransformReplicationClient(client);
        replicationClient.AttachWorld(clientWorld);
        replicationHost.BindScene(hostWorld);
        host.Start(
            JoinKeyframePort,
            "join-keyframe-test",
            TransformReplicationMessages.ProtocolVersion);
        replicationHost.SendSnapshot(hostWorld, 1);
        Assert.True(replicationHost.LastSnapshotStats.IsKeyframe);

        client.Connect(
            "127.0.0.1",
            JoinKeyframePort,
            "join-keyframe-test",
            TransformReplicationMessages.ProtocolVersion);
        NetworkTestHelpers.PumpUntil(host, client, () => client.IsConnected && host.PeerIds.Count == 1);
        replicationHost.SendSnapshot(hostWorld, 2);

        Assert.True(replicationHost.LastSnapshotStats.IsKeyframe);
        Assert.Equal(1, replicationHost.LastSnapshotStats.EntityCount);
    }

    [Fact]
    public void SpawnedEntityAppearsInNextDeltaAndDestroyedEntityIsRemoved()
    {
        var world = SceneWorldFactory.CreateWorld(new SceneDocument());
        using var host = new NetworkHost();
        var replicationHost = new TransformReplicationHost(host, CreateAvatarRegistry());
        replicationHost.BindScene(world);
        replicationHost.SendSnapshot(world, 1);
        Assert.Equal(0, replicationHost.LastSnapshotStats.EntityCount);

        var entity = replicationHost.Spawn("avatar", Vector3.Zero, Vector3.Zero);
        replicationHost.SendSnapshot(world, 2);

        Assert.False(replicationHost.LastSnapshotStats.IsKeyframe);
        Assert.Equal(1, replicationHost.LastSnapshotStats.EntityCount);

        replicationHost.Destroy(entity);
        replicationHost.SendSnapshot(world, 3);
        Assert.False(replicationHost.LastSnapshotStats.IsKeyframe);
        Assert.Equal(0, replicationHost.LastSnapshotStats.EntityCount);
    }

    private static SceneDocument CreateSceneWithReplicatedEntities(int entityCount)
    {
        var scene = new SceneDocument();
        for (var index = 0; index < entityCount; index++)
        {
            var sceneObject = scene.CreateObject($"Replicated{index}");
            sceneObject.AddComponent(new TransformComponent());
            sceneObject.AddComponent(new NetworkReplicationComponent());
        }

        return scene;
    }

    private static NetworkSpawnRegistry CreateAvatarRegistry()
    {
        var registry = new NetworkSpawnRegistry();
        registry.Register("avatar", new EngineComponent[]
        {
            new TransformComponent(),
            new NetworkReplicationComponent()
        });
        return registry;
    }
}
