using LuauEngine.Assets;
using LuauEngine.Rendering;
using LuauEngine.Scene;

namespace LuauEngine.RunScene;

// loads a scene, runs it headlessly for a number of frames, and optionally renders the last frame to a PNG
public static class SceneRunner
{
    public static RunSceneReport Run(RunSceneOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        string scenePath = Path.GetFullPath(options.ScenePath);
        if (!File.Exists(scenePath))
        {
            throw new FileNotFoundException("Scene file '" + scenePath + "' does not exist.", scenePath);
        }

        InputScript inputScript = InputScript.Empty;
        if (options.InputScriptPath is not null)
        {
            inputScript = InputScript.Load(options.InputScriptPath);
        }

        SceneDocument document = SceneSerializer.Deserialize(File.ReadAllText(scenePath));
        string? projectRoot = AssetProjectLoader.ResolveRoot(options.ProjectRoot, scenePath);
        List<string> warnings = new();
        AssetDatabase? assets = AssetProjectLoader.Open(projectRoot, warnings);
        EcsWorld world = SceneWorldFactory.CreateWorld(document);

        SimulationResult simulation = SceneSimulation.Run(
            world,
            assets,
            inputScript,
            options.Frames,
            options.FramesPerSecond,
            options.Width,
            options.Height);

        string? outputPath = null;
        string? backendName = null;
        if (options.OutputPath is not null)
        {
            outputPath = Path.GetFullPath(options.OutputPath);
            backendName = RenderFinalFrame(world, assets, options, outputPath, warnings, simulation.Hud);
        }

        List<ScriptLogMessage> scriptLogs = new();
        List<ScriptLogMessage> scriptErrors = new();
        foreach (LuauEngine.Gameplay.ScriptLogEntry entry in simulation.ScriptLogs)
        {
            ScriptLogMessage message = ScriptLogMessage.From(entry);
            scriptLogs.Add(message);
            if (entry.Level == LuauEngine.Gameplay.ScriptLogLevel.Error)
            {
                scriptErrors.Add(message);
            }
        }

        return new RunSceneReport(
            scenePath,
            options.Frames,
            simulation.FixedSteps,
            simulation.SimulatedSeconds,
            world.Entities.Count,
            CollectObjects(world),
            simulation.FailedSystems,
            scriptLogs,
            scriptErrors,
            warnings,
            outputPath,
            backendName,
            CollectHudTexts(simulation.Hud));
    }

    private static string RenderFinalFrame(
        EcsWorld world,
        AssetDatabase? assets,
        RunSceneOptions options,
        string outputPath,
        List<string> warnings,
        LuauEngine.Gameplay.HudFrame hud)
    {
        RenderFrameRequest request = SceneRenderExtractor.Extract(
            world,
            assets,
            overrideCamera: null,
            options.Width,
            options.Height,
            drawGrid: false);
        warnings.AddRange(request.Warnings);
        RenderOverlay scriptHud = LuauEngine.Gameplay.HudLayout.Resolve(hud, options.Width, options.Height);
        request = request with { Overlay = RenderOverlay.Combine(request.Overlay, scriptHud) };

        using SceneRenderer renderer = new(options.Width, options.Height);
        RenderedFrame frame = renderer.Render(request);
        PngFile.Write(frame, outputPath);
        return renderer.BackendName;
    }

    private static List<string> CollectHudTexts(LuauEngine.Gameplay.HudFrame hud)
    {
        List<string> texts = new();
        foreach (LuauEngine.Gameplay.HudText text in hud.Texts)
        {
            texts.Add(text.Text);
        }

        return texts;
    }

    private static List<ObjectPosition> CollectObjects(EcsWorld world)
    {
        List<Entity> entities = new(world.Entities);
        entities.Sort((first, second) => first.Id.CompareTo(second.Id));

        List<ObjectPosition> objects = new();
        foreach (Entity entity in entities)
        {
            if (!world.TryGetComponent(entity, out NameComponent? name))
            {
                continue;
            }

            if (!world.TryGetComponent(entity, out TransformComponent? transform))
            {
                continue;
            }

            objects.Add(new ObjectPosition(name.Value, transform.Position));
        }

        return objects;
    }
}
