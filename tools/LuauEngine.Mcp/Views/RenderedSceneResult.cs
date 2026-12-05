namespace LuauEngine.Mcp.Views;

public sealed record RenderedSceneResult(
    string OutputPath,
    int Width,
    int Height,
    string Backend,
    double RenderMilliseconds,
    IReadOnlyList<string> Warnings);
