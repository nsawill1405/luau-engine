namespace LuauEngine.RunScene;

// OutputPath null means run without rendering; ProjectRoot null means search upward from the scene file
public sealed record RunSceneOptions(
    string ScenePath,
    int Frames,
    int FramesPerSecond,
    string? ProjectRoot,
    string? InputScriptPath,
    string? OutputPath,
    int Width,
    int Height);
