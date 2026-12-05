namespace LuauEngine.RunScene;

public sealed record SimulationResult(
    long FixedSteps,
    double SimulatedSeconds,
    IReadOnlyList<string> FailedSystems,
    IReadOnlyList<LuauEngine.Gameplay.ScriptLogEntry> ScriptLogs,
    LuauEngine.Gameplay.HudFrame Hud);
