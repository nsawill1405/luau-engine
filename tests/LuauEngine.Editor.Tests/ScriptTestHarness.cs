using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Gameplay;
using LuauEngine.Physics;
using LuauEngine.Physics.TwoD;
using LuauEngine.Runtime;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Tests;

// a temp asset project, a world, and a game loop whose only system is the script system under test
internal sealed class ScriptTestHarness : IDisposable
{
    private readonly TempAssetProject project = new();
    private readonly List<IGameSystem> systems = new();

    public ScriptTestHarness(
        bool withPhysics = false,
        bool withAudio = false,
        TimeSpan? callBudget = null,
        PhysicsWorld2D? physics2D = null,
        ScriptRunOn? runOnFilter = null,
        NetworkScriptHooks? networkHooks = null)
    {
        Assets = new AssetDatabase(project.RootPath);
        if (withPhysics)
        {
            Physics = new PhysicsWorld();
        }

        if (withAudio)
        {
            // the fake device keeps real OpenAL single-context-per-process state out of parallel tests
            Audio = new AudioSystem(new AudioSettings(Output: AudioOutput.Silent), new FakeAudioDevice());
        }

        Physics2D = physics2D;
        System = new ScriptGameSystem(
            Assets, Physics, Audio, Logs.Add, callBudget, physics2D,
            runOnFilter: runOnFilter, networkHooks: networkHooks);
        systems.Add(new SpriteAnimationSystem(Assets));
        systems.Add(System);
        if (Physics is not null)
        {
            systems.Add(new PhysicsGameSystem(Physics));
        }

        if (Physics2D is not null)
        {
            systems.Add(new TilemapCollisionSystem());
            systems.Add(new PhysicsGameSystem2D(Physics2D));
        }

        if (Audio is not null)
        {
            systems.Add(new AudioGameSystem(Audio, AudioClipResolvers.For(Assets)));
        }

        Loop = new GameLoop(World, systems, Input, InputMap.Default);
    }

    public EcsWorld World { get; } = new();

    public InputState Input { get; } = new();

    public AssetDatabase Assets { get; }

    public PhysicsWorld? Physics { get; }

    public PhysicsWorld2D? Physics2D { get; }

    public AudioSystem? Audio { get; }

    public ScriptGameSystem System { get; }

    public GameLoop Loop { get; }

    public List<ScriptLogEntry> Logs { get; } = new();

    public string AddScript(string fileName, string source)
    {
        project.WriteAsset("scripts/" + fileName, source);
        Assets.Refresh();
        bool found = Assets.TryGetId("assets/scripts/" + fileName, out AssetId id);
        return found ? id.ToString() : throw new InvalidOperationException("Script asset was not scanned.");
    }

    public void WriteAssetBytes(string relativePath, byte[] contents)
    {
        project.WriteAssetBytes(relativePath, contents);
    }

    public Entity AddEntity(string name, string? scriptAssetId = null, Vector3? position = null)
    {
        Entity entity = World.CreateEntity();
        World.AddComponent(entity, new NameComponent(name));
        World.AddComponent(entity, new TransformComponent { Position = position ?? Vector3.Zero });
        if (scriptAssetId is not null)
        {
            World.AddComponent(entity, new ScriptComponent { ScriptAssetId = scriptAssetId });
        }

        return entity;
    }

    public void TickFrames(int count, double frameSeconds = 1.0 / 60.0)
    {
        for (int frame = 0; frame < count; frame++)
        {
            Loop.Tick(frameSeconds);
        }
    }

    public int CountLogs(string message)
    {
        int count = 0;
        foreach (ScriptLogEntry entry in Logs)
        {
            if (entry.Message == message)
            {
                count++;
            }
        }

        return count;
    }

    public void Dispose()
    {
        if (Loop.IsRunning)
        {
            Loop.Stop();
        }

        Physics?.Dispose();
        Audio?.Dispose();
        project.Dispose();
    }
}
