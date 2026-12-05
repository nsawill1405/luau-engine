using Avalonia.Headless.XUnit;
using LuauEngine.Editor.Headless;
using Xunit;

namespace LuauEngine.Editor.Tests;

// offscreen captures of the network play chrome for review; no real windows, no visible apps
[Collection(HeadlessEditorCollection.Name)]
public sealed class NetworkPlayCaptureTests
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 900;

    [AvaloniaFact]
    public async Task HostingChipAndJoinCodeRenderInTheStatusBar()
    {
        string outputPng = Path.Combine(OutputDirectory(), "hosting.png");

        EditorSnapshot snapshot = await EditorWindowCapture.CaptureAsync(
            null,
            WindowWidth,
            WindowHeight,
            outputPng,
            viewModel =>
            {
                viewModel.HostPort = 38573;
                viewModel.HostPlayCommand.Execute(null);
            },
            viewModel => viewModel.HostPlayCommand.Execute(null));

        Assert.True(new FileInfo(outputPng).Length > 0);
        Assert.Contains(
            snapshot.RecentConsoleMessages,
            message => message.Contains("Join code:", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public async Task JoinDialogRendersOverTheEditor()
    {
        string outputPng = Path.Combine(OutputDirectory(), "join-dialog.png");

        EditorSnapshot snapshot = await EditorWindowCapture.CaptureAsync(
            null,
            WindowWidth,
            WindowHeight,
            outputPng,
            viewModel => viewModel.OpenJoinDialogCommand.Execute(null));

        Assert.True(new FileInfo(outputPng).Length > 0);
        Assert.Equal(WindowWidth, snapshot.Width);
    }

    private static string OutputDirectory()
    {
        string directory = Path.Combine(RepositoryRoot(), "artifacts", "network-play");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static string RepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, "LuauEngine.sln")))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return directory ?? throw new InvalidOperationException("Could not find the repository root.");
    }
}
