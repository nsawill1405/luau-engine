using LuauEngine.Networking;
using LuauEngine.Physics;
using LuauEngine.Physics.TwoD;
using LuauEngine.Scene;

namespace LuauEngine.Gameplay;

public sealed partial class PlaySession
{
    // the session key is constant because the join code is the real secret; it only scopes handshakes
    private const string NetworkConnectionKey = "luau-engine";

    private NetworkHost? hostTransport;
    private TransformReplicationHost? hostReplication;
    private NetworkClient? clientTransport;
    private TransformReplicationClient? clientReplication;
    private NetworkInputState? remoteInputState;
    private NetworkScriptHooks? networkHooks;
    private NetworkHostInputSystem? hostInputSystem;
    private NetworkHostReplicationSystem? hostReplicationSystem;
    private NetworkClientGameSystem? clientSystem;
    private NetworkPlayOptions? networkOptions;
    private HostMigrator? migrator;
    private Action<ScriptLogEntry>? networkScriptLog;

    public TransformReplicationClient? ClientReplication => clientReplication;

    // null unless the client session opted into migration with a listen port
    public HostMigrator? Migrator => migrator;

    public int? HostPeerCount => hostTransport?.PeerIds.Count;

    // the port the host socket really bound, which differs from the options when they asked for port 0
    public int? HostPort => hostTransport is { IsRunning: true } runningHost ? runningHost.Port : null;

    private void SetupNetworking(NetworkPlayOptions? network, Action<ScriptLogEntry> scriptLog)
    {
        networkOptions = network;
        networkScriptLog = scriptLog;
        if (network is null)
        {
            return;
        }

        int? migrationPort = network.Mode == NetworkPlayMode.Client ? network.MigrationListenPort : null;
        NetworkSettings settings = network.SettingsOverride is { } custom
            ? custom with { JoinCode = network.JoinCode, MigrationListenPort = migrationPort }
            : new NetworkSettings { JoinCode = network.JoinCode, MigrationListenPort = migrationPort };
        NetworkSpawnRegistry registry = new();
        if (network.PlayerTemplate is not null)
        {
            registry.Register(network.PlayerTemplate.SpawnKey, network.PlayerTemplate.Components);
        }

        remoteInputState = new NetworkInputState();
        networkHooks = new NetworkScriptHooks
        {
            Mode = network.Mode,
            RemoteInput = remoteInputState,
        };

        if (network.Mode == NetworkPlayMode.Host)
        {
            hostTransport = new NetworkHost(settings);
            hostReplication = new TransformReplicationHost(hostTransport, registry);
            hostInputSystem = new NetworkHostInputSystem(
                hostTransport,
                hostReplication,
                remoteInputState,
                network.PlayerTemplate,
                message => scriptLog(new ScriptLogEntry(ScriptLogLevel.Info, message, null, null, 0, 0)));
            hostReplicationSystem = new NetworkHostReplicationSystem(hostReplication);
            hostTransport.PeerConnected += peerId => hostReplicationSystem.SendFullStateTo(peerId);
            return;
        }

        clientTransport = new NetworkClient(settings);
        clientReplication = new TransformReplicationClient(clientTransport, registry);
        clientReplication.EnableInterpolation(new InterpolationSettings());
        TransformReplicationClient replicationForHooks = clientReplication;
        networkHooks.LocalPeerIdValue = () => replicationForHooks.LocalPeerId;
        if (network.MigrationListenPort is not null)
        {
            migrator = new HostMigrator(clientReplication, World, registry);
            migrator.MigrationCompleted += becameHost =>
            {
                if (becameHost)
                {
                    // the event fires inside the poll mid-tick, so the system swap waits for the tick boundary
                    pendingHostTransition = true;
                }
            };
            migrator.MigrationFailed += () => NetworkDisconnected?.Invoke(NetworkDisconnectReason.MigrationFailed);
        }

        clientSystem = new NetworkClientGameSystem(clientTransport, clientReplication, migrator);
        clientSystem.Disconnected += reason => NetworkDisconnected?.Invoke(reason);
    }

    private void StartNetworking()
    {
        if (networkOptions is null)
        {
            return;
        }

        if (networkOptions.Mode == NetworkPlayMode.Host)
        {
            hostTransport!.Start(
                networkOptions.Port, NetworkConnectionKey, TransformReplicationMessages.ProtocolVersion);
            hostReplication!.BindScene(World);
            return;
        }

        clientReplication!.AttachWorld(World);
        clientTransport!.Connect(
            networkOptions.Address,
            networkOptions.Port,
            NetworkConnectionKey,
            TransformReplicationMessages.ProtocolVersion);
    }

    // host migration: this session keeps its world and becomes the host in place. physics worlds
    // appear and sync from the migrated transforms, authority scripts start, and the client network
    // system swaps for the host systems over the migrator's replication host.
    private void TransitionToHost()
    {
        if (migrator?.ReplicationHost is null || migrator.Host is null || networkOptions is null)
        {
            return;
        }

        clientTransport?.Stop();
        hostTransport = migrator.Host;
        hostReplication = migrator.ReplicationHost;
        NetworkMode = NetworkPlayMode.Host;
        networkHooks!.Mode = NetworkPlayMode.Host;
        networkHooks.LocalPeerId = null;
        networkHooks.DrivenNetworkIds = hostReplication.HostNetworkIds;

        physics = ScenePhysicsKinds.Has3D(World) ? new PhysicsWorld() : null;
        physics2D = ScenePhysicsKinds.Has2D(World) ? new PhysicsWorld2D() : null;
        scripts?.AttachPhysics(physics, physics2D);

        hostInputSystem = new NetworkHostInputSystem(
            hostTransport,
            hostReplication,
            remoteInputState!,
            networkOptions.PlayerTemplate,
            message => networkScriptLog?.Invoke(new ScriptLogEntry(ScriptLogLevel.Info, message, null, null, 0, 0)));
        hostReplicationSystem = new NetworkHostReplicationSystem(hostReplication);
        hostReplicationSystem.AttachScripts(scripts);
        TransformReplicationHost replicationForJoiners = hostReplication;
        NetworkHostReplicationSystem replicationSystemForJoiners = hostReplicationSystem;
        hostTransport.PeerConnected += peerId => replicationSystemForJoiners.SendFullStateTo(peerId);

        NetworkClientGameSystem oldClientSystem = clientSystem!;
        clientSystem = null;
        loop.RemoveSystem(oldClientSystem);
        loop.InsertSystem(0, hostInputSystem);

        int scriptsIndex = -1;
        for (int index = 0; index < loop.Systems.Count; index++)
        {
            if (ReferenceEquals(loop.Systems[index], scripts))
            {
                scriptsIndex = index;
                break;
            }
        }

        int insertIndex = scriptsIndex >= 0 ? scriptsIndex + 1 : 1;
        if (physics is not null)
        {
            loop.InsertSystem(insertIndex, new PhysicsGameSystem(physics));
            insertIndex++;
        }

        if (physics2D is not null)
        {
            loop.InsertSystem(insertIndex, new PhysicsGameSystem2D(physics2D));
        }

        loop.InsertSystem(loop.Systems.Count, hostReplicationSystem);

        // authority instances start only after the physics systems have synced their bodies
        scripts?.LiftRunOnFilter();
    }

    // graceful host exit: peers get the migration plan and keep playing without this session
    public bool TryLeaveWithMigration()
    {
        if (NetworkMode != NetworkPlayMode.Host || hostReplication is null || hostTransport is null)
        {
            return false;
        }

        if (hostTransport.PeerIds.Count == 0)
        {
            return false;
        }

        hostReplication.LeaveWithMigration();
        return true;
    }

    private void StopNetworking()
    {
        clientTransport?.Stop();
        hostTransport?.Stop();
    }
}
