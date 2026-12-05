namespace LuauEngine.Rendering;

public sealed record SceneRenderReport(
    string OutputPath,
    int Width,
    int Height,
    string BackendName,
    double RenderMilliseconds,
    string? ProjectRoot,
    IReadOnlyList<string> Warnings);
