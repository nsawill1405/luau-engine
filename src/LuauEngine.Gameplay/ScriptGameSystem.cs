using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Physics;
using LuauEngine.Physics.TwoD;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using LuauEngine.Scripting;

namespace LuauEngine.Gameplay;

// runs Luau scripts attached through ScriptComponent: start/update/fixed_update/destroy lifecycle,
// physics contact callbacks, and the engine API namespaces. one broken script only disables its own
// instance; the rest of the world keeps running. owns the LuauRuntime it creates.
public sealed partial class ScriptGameSystem : IGameSystem
{
    private static readonly TimeSpan DefaultCallBudget = TimeSpan.FromMilliseconds(50);

    private readonly LuauRuntime runtime;
    private readonly AssetDatabase? assets;
    private PhysicsWorld? physics;
    private PhysicsWorld2D? physics2D;
    private readonly AudioSystem? audio;
    private readonly Func<string, AudioClipData> resolveClip;
    private readonly Action<ScriptLogEntry> logSink;
    private readonly Dictionary<Entity, ScriptInstance> instances = new();
    private readonly Dictionary<string, LuauModule> moduleCache = new();
    private readonly HashSet<Entity> skippedEntities = new();
    private readonly Dictionary<string, object?> sharedState = new(StringComparer.Ordinal);
    private readonly List<QueuedPhysicsEvent> physicsEvents = new();
    private readonly List<Entity> pendingDestroys = new();
    private readonly Dictionary<int, SoundHandle> scriptSoundHandles = new();
    private int nextScriptSoundHandle;
    private ScriptRunOn? runOnFilter;
    private readonly NetworkScriptHooks? networkHooks;

    // owner-authoritative scripting: instances whose entity and run-on mode match this predicate
    // do not run this step (host skips remote-owned entities; clients skip authority instances on
    // entities they do not own). evaluated every step so ownership changes take effect at once
    public Func<Entity, ScriptRunOn, bool>? InstanceSkip { get; set; }

    // lets specific entities run scripts the run-on filter would otherwise exclude; clients use it
    // so the entities they own with owner authority run their authority scripts locally
    public Func<Entity, bool>? ExtraEligibility { get; set; }

    public int ActiveScriptCount => instances.Values.Count(instance => !instance.Disabled);

    public int DisabledScriptCount => instances.Values.Count(instance => instance.Disabled);
    private GameContext? context;
    private ScriptPhase phase = ScriptPhase.None;
    private ScriptInstance? currentInstance;
    private string? currentLifecycleMethod;
    private bool stopped;

    public ScriptGameSystem(
        AssetDatabase? assets,
        PhysicsWorld? physics,
        AudioSystem? audio,
        Action<ScriptLogEntry> logSink,
        TimeSpan? callBudget = null,
        PhysicsWorld2D? physics2D = null,
        ScriptRunOn? runOnFilter = null,
        NetworkScriptHooks? networkHooks = null)
    {
        ArgumentNullException.ThrowIfNull(logSink);
        this.assets = assets;
        this.physics = physics;
        this.physics2D = physics2D;
        this.audio = audio;
        this.logSink = logSink;
        resolveClip = AudioClipResolvers.For(assets);
        this.runOnFilter = runOnFilter;
        this.networkHooks = networkHooks;

        runtime = new LuauRuntime
        {
            CallBudget = callBudget ?? DefaultCallBudget
        };
        runtime.Printed += OnPrinted;
        RegisterEngineApi();
        runtime.Seal();
        AttachPhysics(physics, physics2D);
    }

    // client sessions start with no physics; when a migration turns the session into the host the
    // new worlds arrive here so the physics api and contact events work for every script
    public void AttachPhysics(PhysicsWorld? physicsWorld, PhysicsWorld2D? physicsWorld2D)
    {
        physics = physicsWorld;
        physics2D = physicsWorld2D;
        if (physics is not null)
        {
            physics.ContactBegan += OnContactBegan;
            physics.ContactEnded += OnContactEnded;
            physics.TriggerEntered += OnTriggerEntered;
            physics.TriggerExited += OnTriggerExited;
        }

        if (physics2D is not null)
        {
            physics2D.ContactBegan += OnContactBegan;
            physics2D.ContactEnded += OnContactEnded;
            physics2D.TriggerEntered += OnTriggerEntered;
            physics2D.TriggerExited += OnTriggerExited;
        }
    }

    // migration to host: everyone-instances keep running untouched, and authority instances start
    // now because the filter no longer excludes them
    public void LiftRunOnFilter()
    {
        runOnFilter = null;
        if (context is not null && !stopped)
        {
            StartNewInstances();
        }
    }

    public void Start(GameContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        this.context = context;
        if (audio is not null)
        {
            // audio sources resolve through the first Update call; priming here lets scripts
            // use audio.play_source inside start() before the first frame runs
            audio.Update(context.World, resolveClip);
        }

        StartNewInstances();
    }

    public void FixedUpdate(GameContext context, double fixedDeltaSeconds)
    {
        if (stopped)
        {
            return;
        }

        // bodies follow component and authority changes only at sync; syncing here means a player
        // spawned or handed back this step already has the right body when its script runs
        physics?.Sync(context.World);
        physics2D?.Sync(context.World);
        phase = ScriptPhase.FixedUpdate;
        DispatchPhysicsEvents();
        DispatchAnimationEvents();
        foreach (ScriptInstance instance in LiveInstancesInOrder())
        {
            CallLifecycle(instance, "fixed_update", fixedDeltaSeconds);
        }

        phase = ScriptPhase.None;
    }

    public void Update(GameContext context, double deltaSeconds)
    {
        if (stopped)
        {
            return;
        }

        phase = ScriptPhase.Update;
        Hud.Clear();
        StartNewInstances();
        ReleaseDisappearedInstances();
        foreach (ScriptInstance instance in LiveInstancesInOrder())
        {
            CallLifecycle(instance, "update", deltaSeconds);
        }

        ProcessPendingDestroys();
        phase = ScriptPhase.None;
    }

    public void Stop(GameContext context)
    {
        if (stopped)
        {
            return;
        }

        stopped = true;
        foreach (ScriptInstance instance in LiveInstancesInOrder())
        {
            CallLifecycle(instance, "destroy", null);
        }

        foreach (ScriptInstance instance in instances.Values)
        {
            instance.Handle.Dispose();
        }

        instances.Clear();
        foreach (LuauModule module in moduleCache.Values)
        {
            module.Dispose();
        }

        moduleCache.Clear();
        sharedState.Clear();
        physicsEvents.Clear();
        pendingDestroys.Clear();
        if (physics is not null)
        {
            physics.ContactBegan -= OnContactBegan;
            physics.ContactEnded -= OnContactEnded;
            physics.TriggerEntered -= OnTriggerEntered;
            physics.TriggerExited -= OnTriggerExited;
        }

        if (physics2D is not null)
        {
            physics2D.ContactBegan -= OnContactBegan;
            physics2D.ContactEnded -= OnContactEnded;
            physics2D.TriggerEntered -= OnTriggerEntered;
            physics2D.TriggerExited -= OnTriggerExited;
        }

        runtime.Dispose();
    }

    private void OnPrinted(string message)
    {
        Log(ScriptLogLevel.Info, message, currentInstance);
    }

    private void Log(ScriptLogLevel level, string message, ScriptInstance? instance)
    {
        Log(level, message, instance?.AssetPath, instance?.EntityName);
    }

    private void Log(ScriptLogLevel level, string message, string? assetPath, string? entityName)
    {
        long frame = context?.Time.FrameNumber ?? 0;
        long fixedStep = context?.Time.FixedStepNumber ?? 0;
        logSink(new ScriptLogEntry(level, message, assetPath, entityName, frame, fixedStep));
    }

    private GameContext RequireContext()
    {
        return context ?? throw new InvalidOperationException("The script system has not started.");
    }

    private sealed class QueuedPhysicsEvent
    {
        public QueuedPhysicsEvent(string method, Entity first, Entity second)
        {
            Method = method;
            First = first;
            Second = second;
        }

        public string Method { get; }

        public Entity First { get; }

        public Entity Second { get; }
    }
}
