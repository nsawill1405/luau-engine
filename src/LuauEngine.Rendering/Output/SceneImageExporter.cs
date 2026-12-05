using System.Diagnostics;
using LuauEngine.Assets;
using LuauEngine.Scene;

namespace LuauEngine.Rendering;

// renders a .scene file offscreen and writes it as a PNG; shared by the render CLI and the MCP tool
public static class SceneImageExporter
{
    public const int MinimumSize = 16;
    public const int MaximumSize = 4096;

    public static SceneRenderReport Export(SceneRenderOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        RequireSize(nameof(options.Width), options.Width);
        RequireSize(nameof(options.Height), options.Height);

        string scenePath = Path.GetFullPath(options.ScenePath);
        if (!File.Exists(scenePath))
        {
            throw new FileNotFoundException("Scene file '" + scenePath + "' does not exist.", scenePath);
        }

        SceneDocument document = SceneSerializer.Deserialize(File.ReadAllText(scenePath));
        string? projectRoot = ResolveProjectRoot(options.ProjectRoot, scenePath);
        List<string> warnings = new();
        AssetDatabase? assets = LoadAssets(projectRoot, warnings);

        RenderFrameRequest request = SceneRenderExtractor.Extract(
            document,
            assets,
            options.OverrideCamera,
            options.Width,
            options.Height,
            options.DrawGrid);
        warnings.AddRange(request.Warnings);

        using SceneRenderer renderer = new(options.Width, options.Height);
        Stopwatch stopwatch = Stopwatch.StartNew();
        RenderedFrame frame = renderer.Render(request);
        stopwatch.Stop();

        string outputPath = Path.GetFullPath(options.OutputPath);
        PngFile.Write(frame, outputPath);
        return new SceneRenderReport(
            outputPath,
            frame.Width,
            frame.Height,
            renderer.BackendName,
            stopwatch.Elapsed.TotalMilliseconds,
            projectRoot,
            warnings);
    }

    public static void RequireSize(string name, int size)
    {
        if (size < MinimumSize || size > MaximumSize)
        {
            throw new ArgumentOutOfRangeException(
                name,
                name + " must be between " + MinimumSize + " and " + MaximumSize + ".");
        }
    }

    private static string? ResolveProjectRoot(string? projectRoot, string scenePath)
    {
        if (projectRoot is null)
        {
            return AssetDatabase.FindProjectRoot(scenePath);
        }

        string fullRoot = Path.GetFullPath(projectRoot);
        if (!Directory.Exists(Path.Combine(fullRoot, "assets")))
        {
            throw new DirectoryNotFoundException("Project root '" + fullRoot + "' has no assets/ directory.");
        }

        return fullRoot;
    }

    private static AssetDatabase? LoadAssets(string? projectRoot, List<string> warnings)
    {
        if (projectRoot is null)
        {
            warnings.Add("No asset project was found; asset references fall back to placeholders.");
            return null;
        }

        AssetDatabase assets = new(projectRoot);
        AssetRefreshResult refresh = assets.Refresh();
        foreach (AssetRefreshError error in refresh.Errors)
        {
            warnings.Add("Asset error in " + error.RelativePath + ": " + error.Message);
        }

        return assets;
    }
}
