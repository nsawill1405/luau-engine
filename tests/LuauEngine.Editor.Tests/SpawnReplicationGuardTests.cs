using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SpawnReplicationGuardTests
{
    [Fact]
    public void HostSpawnAndDestroyValidateReplicationState()
    {
        using var networkHost = new NetworkHost();
        var registry = new NetworkSpawnRegistry();
        registry.Register("avatar", new EngineComponent[]
        {
            new TransformComponent(),
            new NetworkReplicationComponent()
        });
        var replicationHost = new TransformReplicationHost(networkHost, registry);
        var world = SceneWorldFactory.CreateWorld(new SceneDocument());

        Assert.Throws<InvalidOperationException>(
            () => replicationHost.Spawn("avatar", Vector3.Zero, Vector3.Zero));

        replicationHost.BindScene(world);

        Assert.Throws<NetworkReplicationException>(
            () => replicationHost.Spawn("missing", Vector3.Zero, Vector3.Zero));
        Assert.Throws<InvalidOperationException>(
            () => replicationHost.Spawn("avatar", Vector3.Zero, Vector3.Zero, ownerPeerId: 99));
        var unnetworkedEntity = world.CreateEntity();
        Assert.Throws<InvalidOperationException>(() => replicationHost.Destroy(unnetworkedEntity));
    }
}
