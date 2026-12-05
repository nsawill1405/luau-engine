using LuauEngine.RunScene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class RunSceneCommandLineTests
{
    [Fact]
    public void ParsesAllOptions()
    {
        string[] args =
        {
            "--scene", "a/main.scene", "--frames", "120", "--fps", "30", "--project", "a",
            "--input", "taps.json", "--out", "b/final.png", "--width", "640", "--height", "360"
        };

        RunSceneOptions options = RunSceneCommandLine.Parse(args);

        Assert.Equal("a/main.scene", options.ScenePath);
        Assert.Equal(120, options.Frames);
        Assert.Equal(30, options.FramesPerSecond);
        Assert.Equal("a", options.ProjectRoot);
        Assert.Equal("taps.json", options.InputScriptPath);
        Assert.Equal("b/final.png", options.OutputPath);
        Assert.Equal(640, options.Width);
        Assert.Equal(360, options.Height);
    }

    [Fact]
    public void DefaultsLeaveRenderingOff()
    {
        RunSceneOptions options = RunSceneCommandLine.Parse(new[] { "--scene", "main.scene", "--frames", "1" });

        Assert.Equal(RunSceneCommandLine.DefaultFramesPerSecond, options.FramesPerSecond);
        Assert.Null(options.OutputPath);
        Assert.Null(options.InputScriptPath);
        Assert.Null(options.ProjectRoot);
    }

    [Theory]
    [InlineData(new[] { "--frames", "10" }, "--scene is required")]
    [InlineData(new[] { "--scene", "main.scene" }, "--frames is required")]
    [InlineData(new[] { "--scene", "main.txt", "--frames", "10" }, ".scene file")]
    [InlineData(new[] { "--scene", "main.scene", "--frames", "0" }, "--frames must be")]
    [InlineData(new[] { "--scene", "main.scene", "--frames", "ten" }, "--frames must be")]
    [InlineData(new[] { "--scene", "main.scene", "--frames", "10", "--fps", "0" }, "--fps must be")]
    [InlineData(new[] { "--scene", "main.scene", "--frames", "10", "--out", "a.jpg" }, ".png file")]
    [InlineData(new[] { "--scene", "main.scene", "--frames", "10", "--width", "8" }, "--width must be")]
    [InlineData(new[] { "--scene", "main.scene", "--frames", "10", "--speed", "2" }, "Unknown argument")]
    [InlineData(new[] { "--scene", "main.scene", "--frames" }, "needs a value")]
    public void RejectsBadArguments(string[] args, string expectedMessage)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => RunSceneCommandLine.Parse(args));

        Assert.Contains(expectedMessage, exception.Message);
    }
}
