using LuauEngine.Editor.Core.Camera;
using LuauEngine.Rendering;
using LuauEngine.RenderScene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class RenderSceneCommandLineTests
{
    [Fact]
    public void ParsesAllOptions()
    {
        string[] args =
        {
            "--scene", "a/main.scene", "--out", "b/frame.png", "--width", "640", "--height", "480",
            "--project", "a", "--grid"
        };

        SceneRenderOptions options = RenderSceneCommandLine.Parse(args);

        Assert.Equal("a/main.scene", options.ScenePath);
        Assert.Equal("b/frame.png", options.OutputPath);
        Assert.Equal(640, options.Width);
        Assert.Equal(480, options.Height);
        Assert.Equal("a", options.ProjectRoot);
        Assert.True(options.DrawGrid);
    }

    [Fact]
    public void UsesDefaultSize()
    {
        SceneRenderOptions options = RenderSceneCommandLine.Parse(new[] { "--scene", "m.scene", "--out", "f.png" });

        Assert.Equal(RenderSceneCommandLine.DefaultWidth, options.Width);
        Assert.Equal(RenderSceneCommandLine.DefaultHeight, options.Height);
        Assert.Null(options.ProjectRoot);
        Assert.False(options.DrawGrid);
        Assert.Null(options.OverrideCamera);
    }

    [Fact]
    public void EditorCameraFlagUsesTheDefaultEditorView()
    {
        string[] args = { "--scene", "m.scene", "--out", "f.png", "--editor-camera" };

        SceneRenderOptions options = RenderSceneCommandLine.Parse(args);

        EditorCamera editorCamera = new();
        RenderCamera expected = editorCamera.ToViewportCamera(
            RenderSceneCommandLine.DefaultWidth,
            RenderSceneCommandLine.DefaultHeight);
        Assert.NotNull(options.OverrideCamera);
        Assert.Equal(expected.Position, options.OverrideCamera.Position);
        Assert.Equal(expected.View, options.OverrideCamera.View);
        Assert.Equal(expected.Projection, options.OverrideCamera.Projection);
    }

    [Theory]
    [InlineData("--out", "f.png")]
    [InlineData("--scene", "m.txt", "--out", "f.png")]
    [InlineData("--scene", "m.scene", "--out", "f.jpg")]
    [InlineData("--scene", "m.scene", "--out", "f.png", "--width", "0")]
    [InlineData("--scene", "m.scene", "--out", "f.png", "--height")]
    [InlineData("--scene", "m.scene", "--out", "f.png", "--color", "red")]
    public void RejectsBadArguments(params string[] args)
    {
        Assert.Throws<ArgumentException>(() => RenderSceneCommandLine.Parse(args));
    }
}
