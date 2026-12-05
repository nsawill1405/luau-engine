namespace LuauEngine.Rendering;

// ProjectRoot null means search upward from the scene file for a folder with an assets/ directory
public sealed record SceneRenderOptions(
    string ScenePath,
    string OutputPath,
    int Width,
    int Height,
    string? ProjectRoot,
    bool DrawGrid);
