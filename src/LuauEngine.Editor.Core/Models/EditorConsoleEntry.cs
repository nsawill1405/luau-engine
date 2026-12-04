namespace LuauEngine.Editor.Core.Models;

public enum EditorConsoleSeverity
{
    Info,
    Warning,
    Error
}

public sealed class EditorConsoleEntry
{
    public EditorConsoleEntry(EditorConsoleSeverity severity, string message)
    {
        Severity = severity;
        Message = message;
        Timestamp = DateTime.Now;
    }

    public DateTime Timestamp { get; }

    public EditorConsoleSeverity Severity { get; }

    public string Message { get; }

    public string TimeText => Timestamp.ToString("HH:mm:ss");
}
