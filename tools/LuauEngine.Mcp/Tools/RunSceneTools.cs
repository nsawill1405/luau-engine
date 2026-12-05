using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using LuauEngine.Mcp.Workspace;
using LuauEngine.Rendering;
using LuauEngine.RunScene;
using LuauEngine.Scene;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace LuauEngine.Mcp.Tools;

[McpServerToolType]
public static class RunSceneTools
{
    private const int FramesPerSecond = RunSceneCommandLine.DefaultFramesPerSecond;
    private const string PngMimeType = "image/png";

    private static readonly JsonSerializerOptions ResultJsonOptions = new(JsonSerializerDefaults.Web);

    [McpServerTool(Name = "run_scene", ReadOnly = true)]
    [Description(
        "Runs a .scene file headlessly at 60 frames per second with physics and silent audio, " +
        "optionally replaying a JSON input script of { frame, key, down } events. " +
        "Returns frame and fixed-step counts, object positions, failed systems and warnings, " +
        "plus a PNG of the final frame when outputPath is given.")]
    public static async Task<CallToolResult> RunScene(
        WorkspaceRoot root,
        [Description("Root-relative .scene file to run.")] string scenePath,
        [Description("Number of frames to run, from 1 to 100000.")] int frames,
        [Description("Root-relative JSON input script, e.g. [{\"frame\":0,\"key\":\"Space\",\"down\":true}].")]
        string? inputScriptPath = null,
        [Description("Root-relative .png path for the final frame. Omit to skip rendering.")]
        string? outputPath = null)
    {
        RunSceneOptions options = BuildOptions(root, scenePath, frames, inputScriptPath, outputPath);
        RunSceneReport report;
        try
        {
            report = SceneRunner.Run(options);
        }
        catch (Exception exception) when (exception is SceneSerializationException
            or IOException
            or UnauthorizedAccessException
            or FormatException
            or ArgumentException
            or RendererUnavailableException
            or InvalidOperationException)
        {
            throw new McpException("Could not run scene '" + scenePath + "': " + exception.Message, exception);
        }

        RunSceneReport relativeReport = ToRelativePaths(root, report);
        string resultJson = JsonSerializer.Serialize(relativeReport, ResultJsonOptions);
        List<ContentBlock> content = new() { new TextContentBlock { Text = resultJson } };
        if (report.OutputPath is not null)
        {
            byte[] pngBytes = await File.ReadAllBytesAsync(report.OutputPath);
            content.Add(ImageContentBlock.FromBytes(pngBytes, PngMimeType));
        }

        return new CallToolResult { Content = content };
    }

    // checks every argument before the scene loads or any GPU work starts
    public static RunSceneOptions BuildOptions(
        WorkspaceRoot root,
        string scenePath,
        int frames,
        string? inputScriptPath,
        string? outputPath)
    {
        ArgumentNullException.ThrowIfNull(root);
        string resolvedScenePath = root.ResolveScene(scenePath);
        if (!File.Exists(resolvedScenePath))
        {
            throw new McpException("Scene '" + scenePath + "' does not exist.");
        }

        bool framesInRange = frames >= 1 && frames <= RunSceneCommandLine.MaximumFrames;
        if (!framesInRange)
        {
            string maximum = RunSceneCommandLine.MaximumFrames.ToString(CultureInfo.InvariantCulture);
            throw new McpException("frames must be between 1 and " + maximum + ".");
        }

        string? resolvedInputPath = null;
        if (inputScriptPath is not null)
        {
            resolvedInputPath = root.Resolve(inputScriptPath);
            if (!File.Exists(resolvedInputPath))
            {
                throw new McpException("Input script '" + inputScriptPath + "' does not exist.");
            }
        }

        string? resolvedOutputPath = null;
        if (outputPath is not null)
        {
            resolvedOutputPath = root.ResolvePng(outputPath);
        }

        return new RunSceneOptions(
            resolvedScenePath,
            frames,
            FramesPerSecond,
            ProjectRoot: null,
            resolvedInputPath,
            resolvedOutputPath,
            RunSceneCommandLine.DefaultWidth,
            RunSceneCommandLine.DefaultHeight);
    }

    private static RunSceneReport ToRelativePaths(WorkspaceRoot root, RunSceneReport report)
    {
        string? relativeOutput = null;
        if (report.OutputPath is not null)
        {
            relativeOutput = root.ToRelative(report.OutputPath);
        }

        return report with
        {
            ScenePath = root.ToRelative(report.ScenePath),
            OutputPath = relativeOutput
        };
    }
}
