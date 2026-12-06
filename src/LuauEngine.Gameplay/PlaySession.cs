using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Networking;
using LuauEngine.Physics;
using LuauEngine.Physics.TwoD;
using LuauEngine.Runtime;
using LuauEngine.Scene;

namespace LuauEngine.Gameplay;

// owns everything a live run of a scene needs: input, the game loop, physics worlds, audio and scripts.
// scripts run before physics so fixed_update can steer the step about to happen; contact events generated
// by a step reach scripts at the start of the next one. RunScene and editor play mode share this wiring.
public sealed partial class PlaySession : IDisposable
{
    private static readonly HudFrame EmptyHud = new();

    private readonly AssetDatabase? assets;
    private readonly AudioSystem audio;
    private readonly GameLoop loop;
    private readonly ScriptGameSystem? scripts;
    private PhysicsWorld? physics;
    private PhysicsWorld2D? physics2D;
    private bool disposed;
    private bool pendingHostTransition;

    public PlaySession(
        EcsWorld world,
        AssetDatabase? assets,
        AudioOutput audioOutput,
        Action<ScriptLogEntry> scriptLog,
        NetworkPlayOptions? network = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(scriptLog);
        World = world;
        this.assets = assets;
        NetworkMode = network?.Mode ?? NetworkPlayMode.Offline;

        audio = new AudioSystem(new AudioSettings(Output: audioOutput));
        bool isClient = NetworkMode == NetworkPlayMode.Client;
        // clients run a local physics world too: owner-authoritative entities they own are dynamic
        // and everything else is kinematic following replication, so the overlap is exact
        physics = ScenePhysicsKinds.Has3D(world) ? new PhysicsWorld() : null;
        physics2D = ScenePhysicsKinds.Has2D(world) ? new PhysicsWorld2D() : null;

        SetupNetworking(network, scriptLog);

        List<IGameSystem> systems = new();
        if (hostInputSystem is not null)
        {
            systems.Add(hostInputSystem);
        }

        if (clientSystem is not null)
        {
            systems.Add(clientSystem);
        }

        systems.Add(new SpriteAnimationSystem(assets));

        if (SceneScripting.HasScripts(world))
        {
            ScriptRunOn? filter = isClient ? ScriptRunOn.Everyone : null;
            scripts = new ScriptGameSystem(
                assets,
                physics,
                audio,
                scriptLog,
                physics2D: physics2D,
                runOnFilter: filter,
                networkHooks: networkHooks);
            ConfigureAuthorityScriptRules(scripts, isClient);
            systems.Add(scripts);
        }

        if (physics is not null)
        {
            systems.Add(new PhysicsGameSystem(physics));
        }

        if (physics2D is not null)
        {
            systems.Add(new TilemapCollisionSystem());
            systems.Add(new PhysicsGameSystem2D(physics2D));
        }

        systems.Add(new AudioGameSystem(audio, AudioClipResolvers.For(assets)));

        if (hostReplicationSystem is not null)
        {
            // replication runs after physics so snapshots carry the step that just happened
            hostReplicationSystem.AttachScripts(scripts);
            systems.Add(hostReplicationSystem);
        }

        clientSystem?.AttachScripts(scripts);

        Input = new InputState();
        loop = new GameLoop(world, systems, Input, InputMapResolver.Resolve(assets));
        loop.SystemFailed += OnSystemFailed;
    }

    // the single wiring point for owner-authoritative script filtering. host: scripts on entities
    // a remote peer owns do not run here. client: authority scripts run only on owned entities
    private void ConfigureAuthorityScriptRules(ScriptGameSystem scriptSystem, bool isClient)
    {
        EcsWorld worldForRules = World;
        if (!isClient)
        {
            scriptSystem.ExtraEligibility = null;
            scriptSystem.InstanceSkip = (entity, _) => NetworkAuthorityRules.IsRemoteOwnerDriven(worldForRules, entity);
            return;
        }

        TransformReplicationClient? replication = ClientReplication;
        int? LocalPeer() => replication?.LocalPeerId;
        scriptSystem.ExtraEligibility = entity =>
            NetworkAuthorityRules.IsLocallyOwnerDriven(worldForRules, entity, LocalPeer());
        scriptSystem.InstanceSkip = (entity, runOn) =>
            runOn == ScriptRunOn.Authority &&
            !NetworkAuthorityRules.IsLocallyOwnerDriven(worldForRules, entity, LocalPeer());
    }

    public event Action<IGameSystem, Exception>? SystemFailed;

    public EcsWorld World { get; }

    public InputState Input { get; }

    public NetworkPlayMode NetworkMode { get; private set; }

    // client-side: the round trip to the host in milliseconds, for the editor status chip
    public int? NetworkPingMs => clientTransport?.RoundTripTimeMs;

    // fires when a client session ends for any reason; the editor uses it to leave play mode
    public event Action<NetworkDisconnectReason>? NetworkDisconnected;

    // what scripts drew in the most recent update; empty when the scene has no scripts
    public HudFrame Hud => scripts?.Hud ?? EmptyHud;

    public ScriptGameSystem? Scripts => scripts;

    // picks up a saved .inputmap while play mode is already running; invalid files leave the old map active
    public void ReloadInputMap()
    {
        loop.SetInputMap(InputMapResolver.Resolve(assets));
    }

    public GameContext Context => loop.Context;

    public void Start()
    {
        ThrowIfDisposed();
        StartNetworking();
        loop.Start();
    }

    public int Tick(double frameSeconds)
    {
        ThrowIfDisposed();
        int steps = loop.Tick(frameSeconds);
        if (pendingHostTransition)
        {
            pendingHostTransition = false;
            TransitionToHost();
        }

        return steps;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        if (loop.IsRunning)
        {
            loop.Stop();
        }

        StopNetworking();
        migrator?.Dispose();
        clientTransport?.Dispose();
        hostTransport?.Dispose();
        physics?.Dispose();
        audio.Dispose();
    }

    private void OnSystemFailed(IGameSystem system, Exception exception)
    {
        SystemFailed?.Invoke(system, exception);
    }

    private void ThrowIfDisposed()
    {
        if (disposed)
        {
            throw new ObjectDisposedException(nameof(PlaySession));
        }
    }
}
