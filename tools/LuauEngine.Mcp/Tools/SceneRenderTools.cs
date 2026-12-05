using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using LuauEngine.Mcp.Views;
using LuauEngine.Mcp.Workspace;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace LuauEngine.Mcp.Tools;

[McpServerToolType]
public static class SceneRenderTools
{
    private const string DefaultOutputDirectory = "artifacts/mcp";
    private const string TimestampFormat = "yyyyMMdd-HHmmss-fff";
    private const string PngMimeType = "image/png";

    private static readonly JsonSerializerOptions ResultJsonOptions = new(JsonSerializerDefaults.Web);

    [McpServerTool(Name = "render_scene", ReadOnly = true)]
    [Description(
        "Renders a .scene file offscreen through the engine renderer and writes a PNG. " +
        "Assets resolve from the nearest folder above the scene that has an assets/ directory. " +
        "Returns the image with the backend, render time and any placeholder warnings.")]
    public static async Task<CallToolResult> RenderScene(
        WorkspaceRoot root,
        [Description("Root-relative .scene file to render.")] string scenePath,
        [Description("Root-relative .png output path. Defaults to artifacts/mcp/scene-<timestamp>.png.")]
        string? outputPath = null,
        [Description("Image width in pixels.")] int width = 1280,
        [Description("Image height in pixels.")] int height = 720)
    {
        SceneRenderOptions options = BuildOptions(root, scenePath, outputPath, width, height);
        SceneRenderReport report;
        try
        {
            report = SceneImageExporter.Export(options);
        }
        catch (Exception exception) when (exception is SceneSerializationException
            or IOException
            or UnauthorizedAccessException
            or RendererUnavailableException
            or InvalidOperationException)
        {
            throw new McpException("Could not render scene '" + scenePath + "': " + exception.Message, exception);
        }

        RenderedSceneResult result = new(
            root.ToRelative(report.OutputPath),
            report.Width,
            report.Height,
            report.BackendName,
            report.RenderMilliseconds,
            report.Warnings);

        string resultJson = JsonSerializer.Serialize(result, ResultJsonOptions);
        byte[] pngBytes = await File.ReadAllBytesAsync(report.OutputPath);
        TextContentBlock textBlock = new() { Text = resultJson };
        ImageContentBlock imageBlock = ImageContentBlock.FromBytes(pngBytes, PngMimeType);
        return new CallToolResult
        {
            Content = new List<ContentBlock> { textBlock, imageBlock }
        };
    }

    // checks every argument before any GPU work starts
    public static SceneRenderOptions BuildOptions(
        WorkspaceRoot root,
        string scenePath,
        string? outputPath,
        int width,
        int height)
    {
        string resolvedScenePath = root.ResolveScene(scenePath);
        if (!File.Exists(resolvedScenePath))
        {
            throw new McpException("Scene '" + scenePath + "' does not exist.");
        }

        string resolvedOutputPath = ResolveOutputPath(root, outputPath);
        RequireSize("width", width);
        RequireSize("height", height);
        return new SceneRenderOptions(
            resolvedScenePath,
            resolvedOutputPath,
            width,
            height,
            ProjectRoot: null,
            DrawGrid: false);
    }

    private static string ResolveOutputPath(WorkspaceRoot root, string? outputPath)
    {
        if (outputPath is not null)
        {
            return root.ResolvePng(outputPath);
        }

        string timestamp = DateTime.Now.ToString(TimestampFormat, CultureInfo.InvariantCulture);
        string defaultPath = DefaultOutputDirectory + "/scene-" + timestamp + WorkspaceRoot.PngExtension;
        return root.ResolvePng(defaultPath);
    }

    private static void RequireSize(string argumentName, int size)
    {
        bool isInRange = size >= SceneImageExporter.MinimumSize && size <= SceneImageExporter.MaximumSize;
        if (!isInRange)
        {
            throw new McpException(
                argumentName + " must be between " + SceneImageExporter.MinimumSize +
                " and " + SceneImageExporter.MaximumSize + ".");
        }
    }
}
