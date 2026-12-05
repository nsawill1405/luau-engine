using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Gameplay;
using LuauEngine.Physics;
using LuauEngine.Runtime;
using LuauEngine.Scene;

namespace LuauEngine.RunScene;

// drives a world through a game loop at a fixed frame time; audio always goes to the silent device
public static class SceneSimulation
{
    public static SimulationResult Run(
        EcsWorld world,
        AssetDatabase? assets,
        InputScript inputScript,
        int frames,
        int framesPerSecond)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(inputScript);
        inputScript.RequireWithin(frames);

        using PhysicsWorld physics = new();
        using AudioSystem audio = new(new AudioSettings(Output: AudioOutput.Silent));
        List<IGameSystem> systems = new()
        {
            new PhysicsGameSystem(physics),
            new AudioGameSystem(audio, AudioClipResolvers.For(assets))
        };

        InputState input = new();
        GameLoop loop = new(world, systems, input, InputMap.Default);
        List<string> failedSystems = new();
        loop.SystemFailed += (system, exception) =>
        {
            failedSystems.Add(system.GetType().Name + ": " + exception.Message);
        };

        double frameSeconds = 1.0 / framesPerSecond;
        long fixedSteps = 0;
        loop.Start();
        for (int frame = 0; frame < frames; frame++)
        {
            inputScript.ApplyFrame(frame, input);
            fixedSteps += loop.Tick(frameSeconds);
        }

        loop.Stop();
        return new SimulationResult(fixedSteps, loop.Context.Time.TotalSeconds, failedSystems);
    }
}
