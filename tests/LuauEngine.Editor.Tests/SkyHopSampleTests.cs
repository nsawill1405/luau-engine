using LuauEngine.RunScene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// plays the committed sky-hop playtest headlessly, so a change that breaks the sample game fails here
public sealed class SkyHopSampleTests
{
    private const int PlaytestFrames = 600;
    private const string GemPrefix = "Gem ";

    [Fact]
    public void PlaytestCollectsEveryGemAndCompletesTheLevel()
    {
        string sampleRoot = Path.Combine(FindRepositoryRoot(), "samples", "sky-hop");
        RunSceneOptions options = new(
            Path.Combine(sampleRoot, "assets", "scenes", "main.scene"),
            Frames: PlaytestFrames,
            FramesPerSecond: RunSceneCommandLine.DefaultFramesPerSecond,
            ProjectRoot: sampleRoot,
            InputScriptPath: Path.Combine(sampleRoot, "playtest.json"),
            OutputPath: null,
            Width: RunSceneCommandLine.DefaultWidth,
            Height: RunSceneCommandLine.DefaultHeight);

        RunSceneReport report = SceneRunner.Run(options);

        string logs = string.Join(" | ", report.ScriptLogs.Select(entry => entry.Message));
        Assert.Empty(report.Warnings);
        Assert.Empty(report.FailedSystems);
        Assert.Empty(report.ScriptErrors);
        Assert.True(report.ScriptLogs.Count(entry => entry.Message == "level complete") == 1, "Logs: " + logs);
        Assert.Contains(report.ScriptLogs, entry => entry.Message == "gem collected (6/6)");
        Assert.DoesNotContain(report.ScriptLogs, entry => entry.Message.Contains("respawned"));
        Assert.DoesNotContain(report.Objects, entry => entry.Name.StartsWith(GemPrefix, StringComparison.Ordinal));

        ObjectPosition player = report.Objects.Single(entry => entry.Name == "Player");
        Assert.True(player.Position.Y > 0.0, "Player should end above the ground, got " + player.Position.Y);

        // the final frame's hud shows the full count and the completion banner
        Assert.Contains("Gems 6/6", report.Hud);
        Assert.Contains("Level complete!", report.Hud);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "samples", "sky-hop", "assets")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find samples/sky-hop/assets.");
    }
}
