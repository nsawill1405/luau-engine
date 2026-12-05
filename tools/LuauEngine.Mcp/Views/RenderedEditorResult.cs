namespace LuauEngine.Mcp.Views;

public sealed record RenderedEditorResult(
    string OutputPath,
    int Width,
    int Height,
    string WindowTitle,
    int EntityCount,
    IReadOnlyList<string> RecentConsoleMessages);
