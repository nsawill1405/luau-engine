namespace LuauEngine.Gameplay;

// Frame and FixedStep are the game time counters when the entry was logged; both are 0 before the first tick
public sealed record ScriptLogEntry(
    ScriptLogLevel Level,
    string Message,
    string? AssetPath,
    string? EntityName,
    long Frame,
    long FixedStep);
