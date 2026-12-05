using LuauEngine.Networking;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Tests;

internal sealed class MigrationTestMember : IDisposable
{
    public MigrationTestMember(SceneDocument scene, NetworkSettings settings)
    {
        var registry = MigrationTestSession.CreateAvatarRegistry();
        World = SceneWorldFactory.CreateWorld(scene);
        Client = new NetworkClient(settings);
        Replication = new TransformReplicationClient(Client, registry);
        Replication.AttachWorld(World);
        Migrator = new HostMigrator(Replication, World, registry);
        Replication.EntitySpawned += (_, _) => SpawnedCount++;
        Replication.EntityDestroyed += _ => DestroyedCount++;
        Migrator.MigrationStarted += () => StartedCount++;
        Migrator.MigrationCompleted += becameHost => CompletedAs = becameHost;
        Migrator.MigrationFailed += () => FailedCount++;
        Client.Disconnected += reason => FirstDisconnectReason ??= reason;
    }

    public EcsWorld World { get; }

    public NetworkClient Client { get; }

    public TransformReplicationClient Replication { get; }

    public HostMigrator Migrator { get; }

    public bool IsLive { get; set; } = true;

    public int SpawnedCount { get; private set; }

    public int DestroyedCount { get; private set; }

    public int StartedCount { get; private set; }

    public bool? CompletedAs { get; private set; }

    public int FailedCount { get; private set; }

    public NetworkDisconnectReason? FirstDisconnectReason { get; private set; }

    public Dictionary<uint, Entity> CaptureNetworkEntities()
    {
        return World.Query<NetworkIdentityComponent>()
            .ToDictionary(entry => entry.Component.NetworkId.Value, entry => entry.Entity);
    }

    public NetworkIdentityComponent GetIdentity(uint networkId)
    {
        return World.Query<NetworkIdentityComponent>()
            .Single(entry => entry.Component.NetworkId.Value == networkId)
            .Component;
    }

    public void Dispose()
    {
        Migrator.Dispose();
        Client.Dispose();
    }
}
