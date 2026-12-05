namespace LuauEngine.RunScene;

public sealed record ScriptLogMessage(
    string Level,
    string Message,
    string? AssetPath,
    string? EntityName,
    long Frame,
    long FixedStep)
{
    public static ScriptLogMessage From(LuauEngine.Gameplay.ScriptLogEntry entry)
    {
        string level = entry.Level switch
        {
            LuauEngine.Gameplay.ScriptLogLevel.Info => "info",
            LuauEngine.Gameplay.ScriptLogLevel.Warning => "warning",
            _ => "error"
        };

        return new ScriptLogMessage(
            level,
            entry.Message,
            entry.AssetPath,
            entry.EntityName,
            entry.Frame,
            entry.FixedStep);
    }
}
