using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Gameplay;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using Vector2 = System.Numerics.Vector2;

namespace LuauEngine.RunScene;

// drives a world through a game loop at a fixed frame time; audio always goes to the silent device.
// the screen size scripts see is the render size, even when no frame is rendered.
// the system wiring itself lives in PlaySession so editor play mode runs the exact same setup
public static class SceneSimulation
{
    public static SimulationResult Run(
        EcsWorld world,
        AssetDatabase? assets,
        InputScript inputScript,
        int frames,
        int framesPerSecond,
        int screenWidth,
        int screenHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(inputScript);
        inputScript.RequireWithin(frames);

        List<ScriptLogEntry> scriptLogs = new();
        using PlaySession session = new(world, assets, AudioOutput.Silent, scriptLogs.Add);
        List<string> failedSystems = new();
        session.SystemFailed += (system, exception) =>
        {
            failedSystems.Add(system.GetType().Name + ": " + exception.Message);
        };

        InputState input = session.Input;
        input.SetScreenSize(new Vector2(screenWidth, screenHeight));
        double frameSeconds = 1.0 / framesPerSecond;
        long fixedSteps = 0;
        session.Start();
        for (int frame = 0; frame < frames; frame++)
        {
            inputScript.ApplyFrame(frame, input);
            fixedSteps += session.Tick(frameSeconds);
        }

        return new SimulationResult(fixedSteps, session.Context.Time.TotalSeconds, failedSystems, scriptLogs, session.Hud);
    }
}
