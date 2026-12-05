using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// two editor view models in one process: one hosts, one joins over loopback, chips and disconnects
public sealed class EditorNetworkPlayTests
{
    private const double FrameSeconds = 1.0 / 60.0;

    private const string IdleScript = """
        local Script = {}

        function Script:fixed_update(dt)
        end

        return Script
        """;

    [Fact]
    public void HostAndJoinFlowAcrossTwoViewModels()
    {
        using TempAssetProject project = new();
        string scenePath = WriteNetworkScene(project);

        MainWindowViewModel host = OpenScene(project, scenePath);
        MainWindowViewModel client = OpenScene(project, scenePath);

        int hostPort = TestPorts.ReserveUdpPort();
        host.HostPort = hostPort;
        host.HostPlayCommand.Execute(null);
        Assert.True(host.IsPlaying);
        Assert.Equal(NetworkSessionMode.Host, host.NetworkMode);
        Assert.Equal("Hosting · 1 player", host.NetworkStatusText);
        Assert.NotNull(host.HostJoinCodeText);
        Assert.Contains(host.ConsoleEntries, entry => entry.Message.Contains("Join code:", StringComparison.Ordinal));

        // bad join codes never leave edit mode
        client.JoinPlayCommand.Execute(new JoinSessionRequest("127.0.0.1", hostPort, "not-a-code"));
        Assert.False(client.IsPlaying);
        Assert.Contains(client.ConsoleEntries, entry =>
            entry.Severity == EditorConsoleSeverity.Error
            && entry.Message.Contains("join code", StringComparison.Ordinal));

        // migration is covered elsewhere; this test checks the plain disconnect path
        client.JoinMigrationPort = null;
        client.JoinPlayCommand.Execute(new JoinSessionRequest("127.0.0.1", hostPort, host.HostJoinCodeText!));
        Assert.True(client.IsPlaying);
        Assert.Equal(NetworkSessionMode.Client, client.NetworkMode);

        PumpBoth(host, client, () => host.NetworkPlayerCount == 2 && client.NetworkPingMs != null, frames: 400);
        Assert.Equal("Hosting · 2 players", host.NetworkStatusText);
        Assert.StartsWith("Client", client.NetworkStatusText);

        // host stopping drops the client back to edit mode with a console line
        host.TogglePlayCommand.Execute(null);
        Assert.False(host.IsPlaying);
        Assert.Equal(NetworkSessionMode.Offline, host.NetworkMode);

        PumpClient(client, () => !client.IsPlaying, frames: 400);
        Assert.Equal(NetworkSessionMode.Offline, client.NetworkMode);
        Assert.Contains(client.ConsoleEntries, entry =>
            entry.Severity == EditorConsoleSeverity.Error &&
            entry.Message.Contains("Network session ended", StringComparison.Ordinal));

        StopIfPlaying(client);
        StopIfPlaying(host);
    }

    [Fact]
    public void HostButtonTogglesBackToEditMode()
    {
        using TempAssetProject project = new();
        string scenePath = WriteNetworkScene(project);
        MainWindowViewModel host = OpenScene(project, scenePath);

        // port 0 lets the os pick and the console reports the port it really bound
        host.HostPort = 0;
        host.HostPlayCommand.Execute(null);
        Assert.True(host.IsPlaying);
        Assert.Contains(
            host.ConsoleEntries,
            entry => entry.Message.StartsWith("Hosting on port ", StringComparison.Ordinal));
        Assert.DoesNotContain(
            host.ConsoleEntries,
            entry => entry.Message.StartsWith("Hosting on port 0.", StringComparison.Ordinal));
        Assert.Equal("Stop", host.HostButtonText);

        host.HostPlayCommand.Execute(null);
        Assert.False(host.IsPlaying);
        Assert.Equal("Host", host.HostButtonText);
        Assert.Null(host.HostJoinCodeText);

        StopIfPlaying(host);
    }

    private static void StopIfPlaying(MainWindowViewModel viewModel)
    {
        if (viewModel.IsPlaying)
        {
            viewModel.TogglePlayCommand.Execute(null);
        }
    }

    private static string WriteNetworkScene(TempAssetProject project)
    {
        project.WriteAsset("scripts/idle.luau", IdleScript);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        bool found = assets.TryGetId("assets/scripts/idle.luau", out AssetId scriptId);
        Assert.True(found);

        SceneDocument document = new();
        SceneObject player = document.CreateObject("Player");
        player.AddComponent(new TransformComponent());
        player.AddComponent(new ScriptComponent { ScriptAssetId = scriptId.ToString() });
        player.AddComponent(new NetworkReplicationComponent());

        SceneObject template = document.CreateObject("Player 2");
        template.AddComponent(new TransformComponent());
        template.AddComponent(new ScriptComponent { ScriptAssetId = scriptId.ToString() });
        template.AddComponent(new NetworkReplicationComponent());
        template.AddComponent(new NetworkPlayerComponent());

        string scenePath = Path.Combine(project.AssetsPath, "scenes");
        Directory.CreateDirectory(scenePath);
        string fullPath = Path.Combine(scenePath, "main.scene");
        File.WriteAllText(fullPath, SceneSerializer.Serialize(document));
        return fullPath;
    }

    private static MainWindowViewModel OpenScene(TempAssetProject project, string scenePath)
    {
        FakeSceneFileDialog dialog = new();
        MainWindowViewModel viewModel = new(dialog);
        dialog.OpenPath = scenePath;
        viewModel.OpenSceneCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        return viewModel;
    }

    private static void PumpBoth(MainWindowViewModel host, MainWindowViewModel client, Func<bool> done, int frames)
    {
        for (int frame = 0; frame < frames && !done(); frame++)
        {
            host.AdvancePlay(FrameSeconds);
            client.AdvancePlay(FrameSeconds);
            Thread.Sleep(4);
        }

        string hostLog = string.Join(" | ", host.ConsoleEntries.Select(entry => entry.Message));
        string clientLog = string.Join(" | ", client.ConsoleEntries.Select(entry => entry.Message));
        string message = "timed out waiting for the two editor sessions; host: " + hostLog + " client: " + clientLog;
        Assert.True(done(), message);
    }

    private static void PumpClient(MainWindowViewModel client, Func<bool> done, int frames)
    {
        for (int frame = 0; frame < frames && !done(); frame++)
        {
            client.AdvancePlay(FrameSeconds);
            Thread.Sleep(4);
        }

        Assert.True(done(), "timed out waiting for the client editor session");
    }
}
