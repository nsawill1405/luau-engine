namespace LuauEngine.Gameplay;

public sealed record ScriptLogEntry(
    ScriptLogLevel Level,
    string Message,
    string? AssetPath,
    string? EntityName);
