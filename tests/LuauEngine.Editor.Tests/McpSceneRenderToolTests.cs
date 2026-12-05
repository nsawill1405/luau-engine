using LuauEngine.Mcp.Tools;
using LuauEngine.Rendering;
using ModelContextProtocol;
using Xunit;

namespace LuauEngine.Editor.Tests;

// argument checks only; real rendering needs a GPU and runs in stack validation
public sealed class McpSceneRenderToolTests
{
    private const string ScenePath = "scenes/main.scene";

    [Fact]
    public void BuildOptionsResolvesPathsInsideTheWorkspace()
    {
        using TempWorkspace workspace = new();
        workspace.WriteFile(ScenePath, "{}");

        SceneRenderOptions options = SceneRenderTools.BuildOptions(
            workspace.Root,
            ScenePath,
            "out/frame.png",
            320,
            200);

        Assert.Equal(Path.Combine(workspace.DirectoryPath, "scenes", "main.scene"), options.ScenePath);
        Assert.Equal(Path.Combine(workspace.DirectoryPath, "out", "frame.png"), options.OutputPath);
        Assert.Equal(320, options.Width);
        Assert.Equal(200, options.Height);
        Assert.Null(options.ProjectRoot);
    }

    [Fact]
    public void BuildOptionsDefaultsOutputUnderArtifacts()
    {
        using TempWorkspace workspace = new();
        workspace.WriteFile(ScenePath, "{}");

        SceneRenderOptions options = SceneRenderTools.BuildOptions(workspace.Root, ScenePath, null, 320, 200);

        string relativeOutput = workspace.Root.ToRelative(options.OutputPath);
        Assert.StartsWith("artifacts/mcp/scene-", relativeOutput);
        Assert.EndsWith(".png", relativeOutput);
    }

    [Fact]
    public async Task RenderSceneRejectsPathsOutsideTheWorkspace()
    {
        using TempWorkspace workspace = new();

        McpException exception = await Assert.ThrowsAsync<McpException>(
            () => SceneRenderTools.RenderScene(workspace.Root, "../escape.scene"));

        Assert.Contains("outside the workspace root", exception.Message);
    }

    [Fact]
    public async Task RenderSceneRejectsNonSceneFiles()
    {
        using TempWorkspace workspace = new();
        workspace.WriteFile("notes.txt", "hello");

        McpException exception = await Assert.ThrowsAsync<McpException>(
            () => SceneRenderTools.RenderScene(workspace.Root, "notes.txt"));

        Assert.Contains("must end in .scene", exception.Message);
    }

    [Fact]
    public async Task RenderSceneRejectsMissingScenes()
    {
        using TempWorkspace workspace = new();

        McpException exception = await Assert.ThrowsAsync<McpException>(
            () => SceneRenderTools.RenderScene(workspace.Root, ScenePath));

        Assert.Contains("does not exist", exception.Message);
    }

    [Fact]
    public async Task RenderSceneRejectsNonPngOutput()
    {
        using TempWorkspace workspace = new();
        workspace.WriteFile(ScenePath, "{}");

        McpException exception = await Assert.ThrowsAsync<McpException>(
            () => SceneRenderTools.RenderScene(workspace.Root, ScenePath, "frame.jpg"));

        Assert.Contains("must end in .png", exception.Message);
    }

    [Theory]
    [InlineData(8, 200)]
    [InlineData(320, 5000)]
    public async Task RenderSceneRejectsSizesOutOfRange(int width, int height)
    {
        using TempWorkspace workspace = new();
        workspace.WriteFile(ScenePath, "{}");

        McpException exception = await Assert.ThrowsAsync<McpException>(
            () => SceneRenderTools.RenderScene(workspace.Root, ScenePath, null, width, height));

        Assert.Contains("must be between", exception.Message);
    }
}
