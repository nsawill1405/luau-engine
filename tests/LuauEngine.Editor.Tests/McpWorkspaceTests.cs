using LuauEngine.Mcp;
using LuauEngine.Mcp.Tools;
using LuauEngine.Mcp.Views;
using LuauEngine.Mcp.Workspace;
using ModelContextProtocol;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class McpWorkspaceTests
{
    [Theory]
    [InlineData("../outside.scene")]
    [InlineData("nested/../../outside.scene")]
    [InlineData("/etc/outside.scene")]
    public void PathOutsideRootIsRejected(string path)
    {
        using TempWorkspace workspace = new();

        McpException exception = Assert.Throws<McpException>(() => SceneQueryTools.ReadScene(workspace.Root, path));

        Assert.Contains("outside the workspace root", exception.Message);
    }

    [Fact]
    public void NonScenePathIsRejected()
    {
        using TempWorkspace workspace = new();

        McpException exception = Assert.Throws<McpException>(
            () => SceneFileTools.CreateScene(workspace.Root, "level.json", withStarterObjects: false));

        Assert.Contains("must end in .scene", exception.Message);
        Assert.False(File.Exists(Path.Combine(workspace.DirectoryPath, "level.json")));
    }

    [Fact]
    public void ListScenesSkipsBuildAndArtifactDirectories()
    {
        using TempWorkspace workspace = new();
        workspace.WriteFile("scenes/a.scene", "{}");
        workspace.WriteFile("b.scene", "{}");
        workspace.WriteFile("bin/c.scene", "{}");
        workspace.WriteFile("artifacts/d.scene", "{}");
        workspace.WriteFile("notes.txt", "x");

        IReadOnlyList<string> scenes = SceneQueryTools.ListScenes(workspace.Root);

        Assert.Equal(new[] { "b.scene", "scenes/a.scene" }, scenes);
    }

    [Fact]
    public void ValidateSceneReportsInvalidFile()
    {
        using TempWorkspace workspace = new();
        workspace.WriteFile("broken.scene", "{ \"formatVersion\": 99, \"objects\": [] }");

        ValidationResult result = SceneQueryTools.ValidateScene(workspace.Root, "broken.scene");

        Assert.False(result.Valid);
        Assert.Contains("Unsupported scene format version 99", result.Error);
    }

    [Fact]
    public void ValidateSceneAcceptsCreatedScene()
    {
        using TempWorkspace workspace = new();
        SceneFileTools.CreateScene(workspace.Root, "ok.scene", withStarterObjects: true);

        ValidationResult result = SceneQueryTools.ValidateScene(workspace.Root, "ok.scene");

        Assert.True(result.Valid);
        Assert.Null(result.Error);
    }

    [Fact]
    public void CommandLineRootOptionSetsWorkspaceRoot()
    {
        using TempWorkspace workspace = new();

        WorkspaceRoot root = McpCommandLine.ParseWorkspaceRoot(new[] { "--root", workspace.DirectoryPath }, "/");

        Assert.Equal(Path.GetFullPath(workspace.DirectoryPath), root.FullPath);
        Assert.Throws<ArgumentException>(() => McpCommandLine.ParseWorkspaceRoot(new[] { "--verbose" }, "/"));
        Assert.Throws<ArgumentException>(() => McpCommandLine.ParseWorkspaceRoot(new[] { "--root" }, "/"));
    }
}
