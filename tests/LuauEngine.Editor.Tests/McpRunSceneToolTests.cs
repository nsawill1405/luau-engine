using LuauEngine.Mcp.Tools;
using LuauEngine.RunScene;
using ModelContextProtocol;
using Xunit;

namespace LuauEngine.Editor.Tests;

// argument checks only; a real run renders through the GPU and is covered by the RunScene command
public sealed class McpRunSceneToolTests
{
    private const string ScenePath = "scenes/main.scene";

    [Fact]
    public void BuildOptionsResolvesPathsInsideTheWorkspace()
    {
        using TempWorkspace workspace = new();
        workspace.WriteFile(ScenePath, "{}");
        workspace.WriteFile("input/taps.json", "[]");

        RunSceneOptions options = RunSceneTools.BuildOptions(
            workspace.Root,
            ScenePath,
            90,
            "input/taps.json",
            "out/final.png");

        Assert.Equal(Path.Combine(workspace.DirectoryPath, "scenes", "main.scene"), options.ScenePath);
        Assert.Equal(Path.Combine(workspace.DirectoryPath, "input", "taps.json"), options.InputScriptPath);
        Assert.Equal(Path.Combine(workspace.DirectoryPath, "out", "final.png"), options.OutputPath);
        Assert.Equal(90, options.Frames);
        Assert.Equal(RunSceneCommandLine.DefaultFramesPerSecond, options.FramesPerSecond);
    }

    [Fact]
    public void OmittedOutputSkipsRendering()
    {
        using TempWorkspace workspace = new();
        workspace.WriteFile(ScenePath, "{}");

        RunSceneOptions options = RunSceneTools.BuildOptions(workspace.Root, ScenePath, 1, null, null);

        Assert.Null(options.OutputPath);
        Assert.Null(options.InputScriptPath);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(RunSceneCommandLine.MaximumFrames + 1)]
    public void RejectsFrameCountsOutOfRange(int frames)
    {
        using TempWorkspace workspace = new();
        workspace.WriteFile(ScenePath, "{}");

        McpException exception = Assert.Throws<McpException>(
            () => RunSceneTools.BuildOptions(workspace.Root, ScenePath, frames, null, null));

        Assert.Contains("frames must be between", exception.Message);
    }

    [Fact]
    public void RejectsMissingSceneAndInputScript()
    {
        using TempWorkspace workspace = new();

        McpException missingScene = Assert.Throws<McpException>(
            () => RunSceneTools.BuildOptions(workspace.Root, ScenePath, 1, null, null));
        workspace.WriteFile(ScenePath, "{}");
        McpException missingInput = Assert.Throws<McpException>(
            () => RunSceneTools.BuildOptions(workspace.Root, ScenePath, 1, "nope.json", null));

        Assert.Contains("does not exist", missingScene.Message);
        Assert.Contains("Input script 'nope.json'", missingInput.Message);
    }

    [Fact]
    public void RejectsPathsOutsideTheWorkspaceAndNonPngOutput()
    {
        using TempWorkspace workspace = new();
        workspace.WriteFile(ScenePath, "{}");

        McpException escapingInput = Assert.Throws<McpException>(
            () => RunSceneTools.BuildOptions(workspace.Root, ScenePath, 1, "../taps.json", null));
        McpException jpegOutput = Assert.Throws<McpException>(
            () => RunSceneTools.BuildOptions(workspace.Root, ScenePath, 1, null, "final.jpg"));

        Assert.Contains("outside the workspace root", escapingInput.Message);
        Assert.Contains(".png", jpegOutput.Message);
    }

    [Fact]
    public async Task RunSceneRejectsBadArgumentsBeforeRunning()
    {
        using TempWorkspace workspace = new();

        McpException exception = await Assert.ThrowsAsync<McpException>(
            () => RunSceneTools.RunScene(workspace.Root, "../escape.scene", 10));

        Assert.Contains("outside the workspace root", exception.Message);
    }
}
