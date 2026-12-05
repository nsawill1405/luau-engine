namespace LuauEngine.Editor.Headless;

public sealed record EditorSnapshot(
    string OutputPath,
    int Width,
    int Height,
    string WindowTitle,
    int EntityCount,
    IReadOnlyList<string> RecentConsoleMessages);
