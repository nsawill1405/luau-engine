using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

internal sealed class MigrationTestSession : IDisposable
{
    public const string SessionKey = "host-migration-test";
    public const int CandidateTimeoutMs = 800;
    public static readonly TimeSpan MigrationTimeout = TimeSpan.FromSeconds(12);

    private readonly SceneDocument _scene = CreateScene();

    // one flag per member: true members advertise a reserved migration port and can become host.
    // the host itself binds port 0 so the os picks it
    public MigrationTestSession(params bool[] memberCanHost)
    {
        JoinCode = JoinCode.Generate();
        HostWorld = SceneWorldFactory.CreateWorld(_scene);
        Host = new NetworkHost(CreateSettings(null));
        ReplicationHost = new TransformReplicationHost(Host, CreateAvatarRegistry());
        MigrationPorts = ReserveMigrationPorts(memberCanHost);
        Members = MigrationPorts.Select(port => new MigrationTestMember(_scene, CreateSettings(port))).ToList();
    }

    public IReadOnlyList<int?> MigrationPorts { get; }

    public JoinCode JoinCode { get; }

    public EcsWorld HostWorld { get; }

    public NetworkHost Host { get; }

    public TransformReplicationHost ReplicationHost { get; }

    public IReadOnlyList<MigrationTestMember> Members { get; }

    public SceneObjectId CrateId => _scene.Objects.Single(sceneObject => sceneObject.Name == "Crate").Id;

    public SceneObjectId BarrelId => _scene.Objects.Single(sceneObject => sceneObject.Name == "Barrel").Id;

    // joins every member in order, gives each one an avatar, spawns an unowned host avatar and destroys the barrel
    public void StartWithAvatars()
    {
        ReplicationHost.BindScene(HostWorld);
        Host.Start(0, SessionKey, TransformReplicationMessages.ProtocolVersion);
        foreach (var member in Members)
        {
            ConnectMember(member);
        }

        foreach (var member in Members)
        {
            var peerId = member.Replication.LocalPeerId!.Value;
            ReplicationHost.Spawn("avatar", new Vector3(peerId, 0.0, 0.0), Vector3.Zero, peerId);
        }

        ReplicationHost.Spawn("avatar", new Vector3(-1.0, 0.0, 0.0), Vector3.Zero);
        var barrel = HostWorld.Query<SceneObjectReferenceComponent>()
            .Single(entry => entry.Component.SceneObjectId == BarrelId)
            .Entity;
        ReplicationHost.Destroy(barrel);
        ReplicationHost.SendSnapshot(HostWorld, 50);
        var expectedSpawnCount = Members.Count + 1;
        PumpUntil(() => Members.All(member =>
            member.SpawnedCount == expectedSpawnCount &&
            member.Replication.OwnedNetworkId != null &&
            member.Replication.LatestTick == 50 &&
            member.Replication.MigrationPlan?.Members.Count == Members.Count));
    }

    public void ConnectMember(MigrationTestMember member)
    {
        member.Client.Connect("127.0.0.1", Host.Port, SessionKey, TransformReplicationMessages.ProtocolVersion);
        PumpUntil(() => member.Replication.IsSessionReady);
    }

    public void PumpUntilMigrated(Func<MigrationTestMember, bool> memberDone)
    {
        var liveMembers = Members.Where(member => member.IsLive).ToList();
        PumpUntil(() => liveMembers.All(memberDone), MigrationTimeout);
    }

    public void PumpUntil(Func<bool> completed)
    {
        PumpUntil(completed, TimeSpan.FromSeconds(4));
    }

    public void PumpUntil(Func<bool> completed, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        while (!completed() && DateTime.UtcNow < deadline)
        {
            PumpOnce();
        }

        Assert.True(completed(), "Timed out waiting for the migration session.");
    }

    public void PumpFor(TimeSpan duration)
    {
        var deadline = DateTime.UtcNow.Add(duration);
        while (DateTime.UtcNow < deadline)
        {
            PumpOnce();
        }
    }

    public void Dispose()
    {
        foreach (var member in Members)
        {
            member.Dispose();
        }

        Host.Dispose();
    }

    public static NetworkSpawnRegistry CreateAvatarRegistry()
    {
        var registry = new NetworkSpawnRegistry();
        registry.Register("avatar", new EngineComponent[]
        {
            new TransformComponent(),
            new NetworkReplicationComponent
            {
                ReplicateTransform = true,
                AssignToJoiningPeer = true
            }
        });
        return registry;
    }

    private static int?[] ReserveMigrationPorts(bool[] memberCanHost)
    {
        int hostCapableCount = memberCanHost.Count(canHost => canHost);
        int[] reservedPorts = hostCapableCount > 0 ? TestPorts.ReserveUdpPorts(hostCapableCount) : Array.Empty<int>();
        int?[] migrationPorts = new int?[memberCanHost.Length];
        int nextReserved = 0;
        for (int index = 0; index < memberCanHost.Length; index++)
        {
            if (memberCanHost[index])
            {
                migrationPorts[index] = reservedPorts[nextReserved];
                nextReserved++;
            }
        }

        return migrationPorts;
    }

    private NetworkSettings CreateSettings(int? migrationPort)
    {
        return new NetworkSettings(
            DisconnectTimeoutMs: 1000,
            PingIntervalMs: 200,
            ReconnectDelayMs: 100,
            JoinCode: JoinCode,
            MigrationListenPort: migrationPort,
            MigrationCandidateTimeoutMs: CandidateTimeoutMs);
    }

    private void PumpOnce()
    {
        Host.Poll();
        foreach (var member in Members.Where(member => member.IsLive))
        {
            member.Migrator.Poll();
        }

        Thread.Sleep(5);
    }

    private static SceneDocument CreateScene()
    {
        var scene = new SceneDocument();
        foreach (var name in new[] { "Crate", "Barrel" })
        {
            var sceneObject = scene.CreateObject(name);
            sceneObject.AddComponent(new TransformComponent());
            sceneObject.AddComponent(new NetworkReplicationComponent());
        }

        return scene;
    }
}
