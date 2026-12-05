using LuauEngine.RunScene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// plays the committed coin-run playtest headlessly, so a change that breaks the sample game fails here
public sealed class CoinRunSampleTests
{
    private const int PlaytestFrames = 600;
    private const string CoinPrefix = "Coin ";

    [Fact]
    public void PlaytestCollectsEveryCoinAndWins()
    {
        string sampleRoot = Path.Combine(FindRepositoryRoot(), "samples", "coin-run");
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
        Assert.True(report.ScriptLogs.Count(entry => entry.Message == "you win") == 1, "Logs: " + logs);
        Assert.Contains(report.ScriptLogs, entry => entry.Message == "coin collected (8/8)");
        Assert.DoesNotContain(report.Objects, entry => entry.Name.StartsWith(CoinPrefix, StringComparison.Ordinal));

        ObjectPosition player = report.Objects.Single(entry => entry.Name == "Player");
        Assert.True(player.Position.Y > 0.0, "Player should end above the ground, got " + player.Position.Y);

        // the final frame's hud shows the full count and the win banner
        Assert.Contains("Coins 8/8", report.Hud);
        Assert.Contains("You win!", report.Hud);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "samples", "coin-run", "assets")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find samples/coin-run/assets.");
    }
}
