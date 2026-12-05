using LuauEngine.Networking;
using LuauEngine.Networking.Steam;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Tests;

// one Steam user with a lobby client, replication and a migrator, all over the fake Steam network
internal sealed class SteamTestMember : IDisposable
{
    public SteamTestMember(FakeSteamNetwork network, string personaName, SceneDocument scene, bool canBecomeHost)
    {
        var registry = MigrationTestSession.CreateAvatarRegistry();
        Platform = network.CreatePlatform(personaName);
        User = FakeSteamNetwork.UserOf(Platform);
        World = SceneWorldFactory.CreateWorld(scene);
        Client = new SteamLobbyClient(Platform, SteamTestSession.Settings, canBecomeHost);
        Replication = new TransformReplicationClient(Client, registry);
        Replication.AttachWorld(World);
        var factory = new SteamMigrationTransportFactory(Platform, Client, SteamTestSession.LobbyOptions);
        Migrator = new HostMigrator(Replication, World, registry, new SnapshotSettings(), factory);
        Replication.EntitySpawned += (_, _) => SpawnedCount++;
        Replication.SharedStateReceived += state => SharedState = state;
        Migrator.MigrationCompleted += becameHost => CompletedAs = becameHost;
        Migrator.MigrationFailed += () => FailedCount++;
        Client.Disconnected += reason => FirstDisconnectReason ??= reason;
    }

    public SteamPlatform Platform { get; }

    public FakeSteamBackend User { get; }

    public EcsWorld World { get; }

    public SteamLobbyClient Client { get; }

    public TransformReplicationClient Replication { get; }

    public HostMigrator Migrator { get; }

    public bool IsLive { get; set; } = true;

    public int SpawnedCount { get; private set; }

    public IReadOnlyDictionary<string, SharedStateValue>? SharedState { get; private set; }

    public bool? CompletedAs { get; private set; }

    public int FailedCount { get; private set; }

    public NetworkDisconnectReason? FirstDisconnectReason { get; private set; }

    public void Dispose()
    {
        Migrator.Dispose();
        Client.Dispose();
        Platform.Dispose();
    }
}
