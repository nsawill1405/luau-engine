namespace LuauEngine.Rendering;

// ProjectRoot null means search upward from the scene file for a folder with an assets/ directory.
// OverrideCamera null means draw through the scene's first camera.
public sealed record SceneRenderOptions(
    string ScenePath,
    string OutputPath,
    int Width,
    int Height,
    string? ProjectRoot,
    bool DrawGrid,
    RenderCamera? OverrideCamera = null);
