using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class EditorPlayModeTests
{
    private const double FrameSeconds = 1.0 / 60.0;

    [Fact]
    public void PlayRunsScriptsAndInputWithoutTouchingTheDocument()
    {
        using StarterProjectCopy project = new();
        MainWindowViewModel viewModel = OpenStarterScene(project);
        TransformComponent documentBefore = PlayerTransform(viewModel);

        viewModel.TogglePlayCommand.Execute(null);
        Assert.True(viewModel.IsPlaying);
        Assert.NotNull(viewModel.PlayWorld);
        Assert.Contains(viewModel.ConsoleEntries, entry =>
            entry.Severity == EditorConsoleSeverity.Info && entry.Message.Contains("player script running as Player"));

        viewModel.PlayKeyDown(Runtime.Key.D);
        for (int frame = 0; frame < 30; frame++)
        {
            viewModel.AdvancePlay(FrameSeconds);
        }

        double playX = PlayerPosition(viewModel.PlayWorld!).X;
        Assert.True(playX > 2.0, "expected the player to move right, got x " + playX);

        TransformComponent documentAfter = PlayerTransform(viewModel);
        Assert.Equal(documentBefore.Position, documentAfter.Position);
        Assert.False(viewModel.IsDirty);

        viewModel.TogglePlayCommand.Execute(null);
        Assert.False(viewModel.IsPlaying);
        Assert.Null(viewModel.PlayWorld);
        Assert.Equal("Edit mode", viewModel.ModeText);
        Assert.False(viewModel.IsDirty);
    }


    [Fact]
    public void PlayDiagnosticsOverlayReportsFrameWorldScriptAndNetworkStats()
    {
        using StarterProjectCopy project = new();
        MainWindowViewModel viewModel = OpenStarterScene(project);
        Assert.False(viewModel.IsPlayDiagnosticsVisible);

        viewModel.TogglePlayDiagnosticsCommand.Execute(null);
        viewModel.TogglePlayCommand.Execute(null);
        viewModel.AdvancePlay(FrameSeconds);

        Assert.True(viewModel.IsPlayDiagnosticsVisible);
        Assert.Contains("FPS", viewModel.PlayDiagnosticsText);
        Assert.Contains("entities", viewModel.PlayDiagnosticsText);
        Assert.Contains("scripts 1", viewModel.PlayDiagnosticsText);
        Assert.Contains("offline", viewModel.PlayDiagnosticsText);

        viewModel.TogglePlayCommand.Execute(null);
        Assert.False(viewModel.IsPlayDiagnosticsVisible);
        Assert.Equal(string.Empty, viewModel.PlayDiagnosticsText);
    }

    [Fact]
    public void ProjectInputMapRemapsPlayModeInput()
    {
        using StarterProjectCopy project = new();
        string json = LuauEngine.Runtime.InputMapSerializer.DefaultJson().Replace(
            "[\"D\", \"Right\"]",
            "[\"H\", \"Right\"]");
        File.WriteAllText(Path.Combine(project.RootPath, "assets", "input.inputmap"), json);

        MainWindowViewModel viewModel = OpenStarterScene(project);
        viewModel.TogglePlayCommand.Execute(null);
        double startX = PlayerPosition(viewModel.PlayWorld!).X;
        viewModel.PlayKeyDown(Runtime.Key.D);
        for (int frame = 0; frame < 20; frame++)
        {
            viewModel.AdvancePlay(FrameSeconds);
        }

        double xAfterD = PlayerPosition(viewModel.PlayWorld!).X;
        viewModel.PlayKeyUp(Runtime.Key.D);
        viewModel.PlayKeyDown(Runtime.Key.H);
        for (int frame = 0; frame < 20; frame++)
        {
            viewModel.AdvancePlay(FrameSeconds);
        }

        double xAfterH = PlayerPosition(viewModel.PlayWorld!).X;
        Assert.Equal(startX, xAfterD);
        Assert.True(xAfterH > xAfterD, "expected H to move right after remapping, x " + xAfterH);
        viewModel.TogglePlayCommand.Execute(null);
    }

    [Fact]
    public void PauseFreezesTheWorldAndResumeContinues()
    {
        using StarterProjectCopy project = new();
        MainWindowViewModel viewModel = OpenStarterScene(project);
        viewModel.TogglePlayCommand.Execute(null);
        viewModel.PlayKeyDown(Runtime.Key.D);
        viewModel.AdvancePlay(FrameSeconds);
        double beforePause = PlayerPosition(viewModel.PlayWorld!).X;

        viewModel.TogglePauseCommand.Execute(null);
        Assert.True(viewModel.IsPaused);
        viewModel.AdvancePlay(FrameSeconds);
        viewModel.AdvancePlay(FrameSeconds);
        Assert.Equal(beforePause, PlayerPosition(viewModel.PlayWorld!).X);

        viewModel.TogglePauseCommand.Execute(null);
        viewModel.AdvancePlay(FrameSeconds);
        Assert.True(PlayerPosition(viewModel.PlayWorld!).X > beforePause);
        viewModel.TogglePlayCommand.Execute(null);
    }

    [Fact]
    public void ScriptErrorDuringPlayIsLoggedAndPlayContinues()
    {
        using StarterProjectCopy project = new();
        File.WriteAllText(
            Path.Combine(project.RootPath, "assets", "scripts", "player_movement.luau"),
            "local S = {}\nfunction S:update(dt)\n  error('boom')\nend\nreturn S\n");
        MainWindowViewModel viewModel = OpenStarterScene(project);

        viewModel.TogglePlayCommand.Execute(null);
        Assert.True(viewModel.IsPlaying);
        viewModel.AdvancePlay(FrameSeconds);
        viewModel.AdvancePlay(FrameSeconds);

        Assert.True(viewModel.IsPlaying);
        Assert.Contains(viewModel.ConsoleEntries, entry =>
            entry.Severity == EditorConsoleSeverity.Error
            && entry.Message.Contains("player_movement.luau")
            && entry.Message.Contains("boom"));
        viewModel.TogglePlayCommand.Execute(null);
    }

    [Fact]
    public void NewSceneWhilePlayingStopsPlay()
    {
        using StarterProjectCopy project = new();
        MainWindowViewModel viewModel = OpenStarterScene(project);
        viewModel.TogglePlayCommand.Execute(null);
        Assert.True(viewModel.IsPlaying);

        viewModel.NewSceneCommand.Execute(null);
        Assert.False(viewModel.IsPlaying);
        Assert.Null(viewModel.PlayWorld);
    }

    [Fact]
    public async Task OpenSceneWhilePlayingStopsPlay()
    {
        using StarterProjectCopy project = new();
        FakeSceneFileDialog dialog = new();
        MainWindowViewModel viewModel = new(dialog);
        dialog.SavePath = project.ScenePath;
        await viewModel.SaveSceneAsCommand.ExecuteAsync(null);
        viewModel.TogglePlayCommand.Execute(null);
        Assert.True(viewModel.IsPlaying);

        dialog.OpenPath = project.ScenePath;
        await viewModel.OpenSceneCommand.ExecuteAsync(null);
        Assert.False(viewModel.IsPlaying);
    }

    [Fact]
    public void InvalidSceneLeavesEditModeWithAConsoleError()
    {
        using StarterProjectCopy project = new();
        MainWindowViewModel viewModel = OpenStarterScene(project);
        SceneObject player = viewModel.Document.Objects.First(o => o.Name == "Player");
        player.AddComponent(new ColorTintComponent());

        viewModel.TogglePlayCommand.Execute(null);

        Assert.False(viewModel.IsPlaying);
        Assert.Null(viewModel.PlayWorld);
        Assert.Contains(viewModel.ConsoleEntries, entry =>
            entry.Severity == EditorConsoleSeverity.Error && entry.Message.Contains("Could not start play mode"));
    }

    [Fact]
    public void ScriptLogsInTheConsoleStartWithTheirFrameNumber()
    {
        using StarterProjectCopy project = new();
        MainWindowViewModel viewModel = OpenStarterScene(project);

        viewModel.TogglePlayCommand.Execute(null);

        // the starter player logs from start(), before the first frame
        Assert.Contains(viewModel.ConsoleEntries, entry =>
            entry.Message.StartsWith("[f 0] ") && entry.Message.Contains("player script running as Player"));
        Assert.Equal("[f 412] ", MainWindowViewModel.FormatFramePrefix(412));
        viewModel.TogglePlayCommand.Execute(null);
    }

    [Fact]
    public void InputForwardingIsANoopOutsidePlayMode()
    {
        FakeSceneFileDialog dialog = new();
        MainWindowViewModel viewModel = new(dialog);
        viewModel.PlayKeyDown(Runtime.Key.D);
        viewModel.ReleasePlayInput();
        Assert.Null(viewModel.PlayInput);
    }

    private static MainWindowViewModel OpenStarterScene(StarterProjectCopy project)
    {
        FakeSceneFileDialog dialog = new();
        MainWindowViewModel viewModel = new(dialog);
        dialog.OpenPath = project.ScenePath;
        viewModel.OpenSceneCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        return viewModel;
    }

    private static TransformComponent PlayerTransform(MainWindowViewModel viewModel)
    {
        foreach (SceneObject sceneObject in viewModel.Document.Objects)
        {
            if (sceneObject.Name == "Player")
            {
                return sceneObject.GetComponent<TransformComponent>()!;
            }
        }

        throw new InvalidOperationException("The starter scene has no Player object.");
    }

    private static System.Numerics.Vector3 PlayerPosition(EcsWorld world)
    {
        foreach ((Entity entity, NameComponent name) in world.Query<NameComponent>())
        {
            if (name.Value != "Player")
            {
                continue;
            }

            TransformComponent transform = world.GetComponent<TransformComponent>(entity);
            return new System.Numerics.Vector3(
                (float)transform.Position.X,
                (float)transform.Position.Y,
                (float)transform.Position.Z);
        }

        throw new InvalidOperationException("The play world has no Player entity.");
    }

    private sealed class StarterProjectCopy : IDisposable
    {
        public StarterProjectCopy()
        {
            RootPath = Path.Combine(Path.GetTempPath(), "luau-play-test-" + Guid.NewGuid().ToString("N"));
            CopyDirectory(FindStarterAssets(), Path.Combine(RootPath, "assets"));
            ScenePath = Path.Combine(RootPath, "assets", "scenes", "main.scene");
        }

        public string RootPath { get; }

        public string ScenePath { get; }

        public void Dispose()
        {
            if (Directory.Exists(RootPath))
            {
                Directory.Delete(RootPath, recursive: true);
            }
        }

        private static string FindStarterAssets()
        {
            string? directory = AppContext.BaseDirectory;
            while (directory is not null)
            {
                string candidate = Path.Combine(directory, "samples", "starter", "assets");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }

                directory = Path.GetDirectoryName(directory);
            }

            throw new InvalidOperationException("Could not find samples/starter/assets above the test output.");
        }

        private static void CopyDirectory(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach (string file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
            }

            foreach (string child in Directory.GetDirectories(source))
            {
                CopyDirectory(child, Path.Combine(target, Path.GetFileName(child)));
            }
        }
    }
}
