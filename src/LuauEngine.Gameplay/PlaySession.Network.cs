using LuauEngine.Networking;
using LuauEngine.Runtime;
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
    // matches the GameLoop default; owner validation measures travel in host fixed steps
    private const double fixedStepSeconds = GameLoopOptions.DefaultFixedDeltaSeconds;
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
            hostReplication.ConfigureOwnerValidation(fixedStepSeconds);
            ApplyHostAuthorityRules();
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
        clientSystem.ConfigureOwnerSimulation(() => physics, () => physics2D);

        // owner-authoritative simulation: snapshots never overwrite entities this client owns,
        // everything else dynamic turns kinematic and follows replication, and the owned entities
        // run their authority scripts locally
        TransformReplicationClient replicationForRules = clientReplication;
        EcsWorld worldForRules = World;
        int? LocalPeer() => replicationForRules.LocalPeerId;
        clientReplication.SkipSnapshotNetworkIds = networkId =>
        {
            Entity? entity = replicationForRules.GetEntityForNetworkId(networkId);
            return entity is not null && NetworkAuthorityRules.IsLocallyOwnerDriven(worldForRules, entity.Value, LocalPeer());
        };
        PhysicsWorld? physics3D = physics;
        PhysicsWorld2D? physics2DWorld = physics2D;
        if (physics3D is not null)
        {
            physics3D.KinematicOverride = entity =>
                !NetworkAuthorityRules.IsLocallyOwnerDriven(worldForRules, entity, LocalPeer());
        }

        if (physics2DWorld is not null)
        {
            physics2DWorld.KinematicOverride = entity =>
                !NetworkAuthorityRules.IsLocallyOwnerDriven(worldForRules, entity, LocalPeer());
        }
    }

    // host-side owner authority: the host skips scripts on entities remote peers own and treats
    // them as kinematic in physics, so the owner's simulation drives them and contacts still push
    private void ApplyHostAuthorityRules()
    {
        EcsWorld worldForRules = World;
        if (physics is not null)
        {
            physics.KinematicOverride = entity => NetworkAuthorityRules.IsRemoteOwnerDriven(worldForRules, entity);
        }

        if (physics2D is not null)
        {
            physics2D.KinematicOverride = entity => NetworkAuthorityRules.IsRemoteOwnerDriven(worldForRules, entity);
        }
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

        // clients already simulate their owned entities, so their physics worlds and systems carry
        // over; only a world the client never needed is created here
        bool creates3D = physics is null && ScenePhysicsKinds.Has3D(World);
        bool creates2D = physics2D is null && ScenePhysicsKinds.Has2D(World);
        if (creates3D)
        {
            physics = new PhysicsWorld();
        }

        if (creates2D)
        {
            physics2D = new PhysicsWorld2D();
        }

        scripts?.AttachPhysics(physics, physics2D);
        hostReplication.ConfigureOwnerValidation(fixedStepSeconds);
        ApplyHostAuthorityRules();
        if (scripts is not null)
        {
            // the client rules key off the client peer id, which no longer exists on a host
            ConfigureAuthorityScriptRules(scripts, isClient: false);
        }

        // entities this client owned before migration become host-local: ownership clears so the
        // host simulates and drives them like any other unowned entity
        foreach ((Entity ownedEntity, NetworkIdentityComponent ownedIdentity) in World.Query<NetworkIdentityComponent>())
        {
            if (ownedIdentity.OwnerPeerId is not null &&
                hostReplication.HostNetworkIds.Contains(ownedIdentity.NetworkId.Value))
            {
                ownedIdentity.OwnerPeerId = null;
            }
        }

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
        if (creates3D)
        {
            loop.InsertSystem(insertIndex, new PhysicsGameSystem(physics!));
            insertIndex++;
        }

        if (creates2D)
        {
            loop.InsertSystem(insertIndex, new PhysicsGameSystem2D(physics2D!));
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
