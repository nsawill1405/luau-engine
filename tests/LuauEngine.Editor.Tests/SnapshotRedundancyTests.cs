using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SnapshotRedundancyTests
{
    [Fact]
    public void ChangedEntityAppearsInThreeDeltasThenDropsOut()
    {
        var world = CreateWorldWithOneReplicatedEntity();
        using var host = new NetworkHost();
        var replicationHost = new TransformReplicationHost(
            host,
            new NetworkSpawnRegistry(),
            new SnapshotSettings(
                TicksPerSnapshot: 1,
                SnapshotsPerKeyframe: 20,
                RedundantSnapshots: 3));
        replicationHost.BindScene(world);
        replicationHost.SendSnapshot(world, 1);
        var entity = world.Query<NetworkIdentityComponent>().Single().Entity;
        var transform = world.GetComponent<TransformComponent>(entity);
        transform.Position = new Vector3(4.0, 0.0, 0.0);

        replicationHost.SendSnapshot(world, 2);
        Assert.False(replicationHost.LastSnapshotStats.IsKeyframe);
        Assert.Equal(1, replicationHost.LastSnapshotStats.EntityCount);

        replicationHost.SendSnapshot(world, 3);
        Assert.Equal(1, replicationHost.LastSnapshotStats.EntityCount);

        replicationHost.SendSnapshot(world, 4);
        Assert.Equal(1, replicationHost.LastSnapshotStats.EntityCount);

        replicationHost.SendSnapshot(world, 5);
        Assert.Equal(0, replicationHost.LastSnapshotStats.EntityCount);
    }

    [Fact]
    public void RedundantSnapshotsOneMatchesPreviousDeltaBehaviour()
    {
        var world = CreateWorldWithOneReplicatedEntity();
        using var host = new NetworkHost();
        var replicationHost = new TransformReplicationHost(
            host,
            new NetworkSpawnRegistry(),
            new SnapshotSettings(
                TicksPerSnapshot: 1,
                SnapshotsPerKeyframe: 20,
                RedundantSnapshots: 1));
        replicationHost.BindScene(world);
        replicationHost.SendSnapshot(world, 1);
        var entity = world.Query<NetworkIdentityComponent>().Single().Entity;
        var transform = world.GetComponent<TransformComponent>(entity);
        transform.Position = new Vector3(4.0, 0.0, 0.0);

        replicationHost.SendSnapshot(world, 2);
        Assert.Equal(1, replicationHost.LastSnapshotStats.EntityCount);
        replicationHost.SendSnapshot(world, 3);
        Assert.Equal(0, replicationHost.LastSnapshotStats.EntityCount);
    }

    private static EcsWorld CreateWorldWithOneReplicatedEntity()
    {
        var scene = new SceneDocument();
        var sceneObject = scene.CreateObject("Replicated");
        sceneObject.AddComponent(new TransformComponent());
        sceneObject.AddComponent(new NetworkReplicationComponent());
        return SceneWorldFactory.CreateWorld(scene);
    }
}
