namespace LuauEngine.RunScene;

public sealed record RunSceneReport(
    string ScenePath,
    int Frames,
    long FixedSteps,
    double SimulatedSeconds,
    int EntityCount,
    IReadOnlyList<ObjectPosition> Objects,
    IReadOnlyList<string> FailedSystems,
    IReadOnlyList<ScriptLogMessage> ScriptLogs,
    IReadOnlyList<ScriptLogMessage> ScriptErrors,
    IReadOnlyList<string> Warnings,
    string? OutputPath,
    string? BackendName,
    IReadOnlyList<string> Hud);
