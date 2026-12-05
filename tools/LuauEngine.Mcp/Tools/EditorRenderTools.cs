using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using LuauEngine.Editor.Headless;
using LuauEngine.Mcp.Views;
using LuauEngine.Mcp.Workspace;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace LuauEngine.Mcp.Tools;

[McpServerToolType]
public static class EditorRenderTools
{
    private const string DefaultOutputDirectory = "artifacts/mcp";
    private const string TimestampFormat = "yyyyMMdd-HHmmss-fff";
    private const string PngMimeType = "image/png";

    private static readonly JsonSerializerOptions ResultJsonOptions = new(JsonSerializerDefaults.Web);

    [McpServerTool(Name = "render_editor", ReadOnly = true)]
    [Description(
        "Renders the editor window headlessly to a PNG, optionally after opening a scene. " +
        "Returns the image with the window title, entity count and recent console messages.")]
    public static async Task<CallToolResult> RenderEditor(
        WorkspaceRoot root,
        EditorSnapshotRenderer renderer,
        [Description("Root-relative .png output path. Defaults to artifacts/mcp/editor-<timestamp>.png.")]
        string? outputPath = null,
        [Description("Root-relative .scene file to open first, or omit for the starter scene.")]
        string? scenePath = null,
        [Description("Window width in pixels.")] int width = 1600,
        [Description("Window height in pixels.")] int height = 1000)
    {
        string resolvedOutputPath = ResolveOutputPath(root, outputPath);
        string? resolvedScenePath = null;
        if (scenePath is not null)
        {
            resolvedScenePath = root.ResolveScene(scenePath);
        }

        RequireSize("width", width);
        RequireSize("height", height);

        EditorSnapshot snapshot = await renderer.RenderAsync(resolvedScenePath, width, height, resolvedOutputPath);
        RenderedEditorResult result = new(
            root.ToRelative(snapshot.OutputPath),
            snapshot.Width,
            snapshot.Height,
            snapshot.WindowTitle,
            snapshot.EntityCount,
            snapshot.RecentConsoleMessages);

        string resultJson = JsonSerializer.Serialize(result, ResultJsonOptions);
        byte[] pngBytes = await File.ReadAllBytesAsync(snapshot.OutputPath);
        TextContentBlock textBlock = new() { Text = resultJson };
        ImageContentBlock imageBlock = ImageContentBlock.FromBytes(pngBytes, PngMimeType);
        return new CallToolResult
        {
            Content = new List<ContentBlock> { textBlock, imageBlock }
        };
    }

    private static string ResolveOutputPath(WorkspaceRoot root, string? outputPath)
    {
        if (outputPath is not null)
        {
            return root.ResolvePng(outputPath);
        }

        string timestamp = DateTime.Now.ToString(TimestampFormat, CultureInfo.InvariantCulture);
        string defaultPath = DefaultOutputDirectory + "/editor-" + timestamp + WorkspaceRoot.PngExtension;
        return root.ResolvePng(defaultPath);
    }

    private static void RequireSize(string argumentName, int size)
    {
        bool isInRange = size >= EditorSnapshotRenderer.MinimumSize && size <= EditorSnapshotRenderer.MaximumSize;
        if (!isInRange)
        {
            throw new McpException(
                argumentName + " must be between " + EditorSnapshotRenderer.MinimumSize +
                " and " + EditorSnapshotRenderer.MaximumSize + ".");
        }
    }
}
