using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Physics;
using LuauEngine.Physics.TwoD;
using LuauEngine.Runtime;
using LuauEngine.Scene;

namespace LuauEngine.Gameplay;

// owns everything a live run of a scene needs: input, the game loop, physics worlds, audio and scripts.
// scripts run before physics so fixed_update can steer the step about to happen; contact events generated
// by a step reach scripts at the start of the next one. RunScene and editor play mode share this wiring.
public sealed class PlaySession : IDisposable
{
    private static readonly HudFrame EmptyHud = new();

    private readonly AudioSystem audio;
    private readonly PhysicsWorld? physics;
    private readonly PhysicsWorld2D? physics2D;
    private readonly GameLoop loop;
    private readonly ScriptGameSystem? scripts;
    private bool disposed;

    public PlaySession(
        EcsWorld world,
        AssetDatabase? assets,
        AudioOutput audioOutput,
        Action<ScriptLogEntry> scriptLog)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(scriptLog);
        World = world;

        audio = new AudioSystem(new AudioSettings(Output: audioOutput));
        physics = ScenePhysicsKinds.Has3D(world) ? new PhysicsWorld() : null;
        physics2D = ScenePhysicsKinds.Has2D(world) ? new PhysicsWorld2D() : null;

        List<IGameSystem> systems = new();
        if (SceneScripting.HasScripts(world))
        {
            scripts = new ScriptGameSystem(assets, physics, audio, scriptLog, physics2D: physics2D);
            systems.Add(scripts);
        }

        if (physics is not null)
        {
            systems.Add(new PhysicsGameSystem(physics));
        }

        if (physics2D is not null)
        {
            systems.Add(new PhysicsGameSystem2D(physics2D));
        }

        systems.Add(new AudioGameSystem(audio, AudioClipResolvers.For(assets)));

        Input = new InputState();
        loop = new GameLoop(world, systems, Input, InputMap.Default);
        loop.SystemFailed += OnSystemFailed;
    }

    public event Action<IGameSystem, Exception>? SystemFailed;

    public EcsWorld World { get; }

    public InputState Input { get; }

    // what scripts drew in the most recent update; empty when the scene has no scripts
    public HudFrame Hud => scripts?.Hud ?? EmptyHud;

    public GameContext Context => loop.Context;

    public void Start()
    {
        ThrowIfDisposed();
        loop.Start();
    }

    public int Tick(double frameSeconds)
    {
        ThrowIfDisposed();
        return loop.Tick(frameSeconds);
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
