using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// three editor view models in one process: when the host stops with peers connected, the first
// client migrates into the host role and the second one stays a client
public sealed class EditorMigrationTests
{
    private const double FrameSeconds = 1.0 / 60.0;

    private const string IdleScript = """
        local Script = {}

        function Script:fixed_update(dt)
        end

        return Script
        """;

    [Fact]
    public void HostStopWithPeersMigratesTheSessionToAClient()
    {
        using TempAssetProject project = new();
        string scenePath = WriteNetworkScene(project);

        MainWindowViewModel host = OpenScene(scenePath);
        MainWindowViewModel clientA = OpenScene(scenePath);
        MainWindowViewModel clientB = OpenScene(scenePath);

        // clients advertise their migration ports before anything binds them, so all three are reserved up front
        int[] ports = TestPorts.ReserveUdpPorts(3);
        int hostPort = ports[0];
        int clientAMigrationPort = ports[1];
        int clientBMigrationPort = ports[2];
        host.HostPort = hostPort;
        host.HostPlayCommand.Execute(null);
        Assert.True(host.IsPlaying);
        string joinCode = host.HostJoinCodeText!;

        clientA.JoinMigrationPort = clientAMigrationPort;
        clientA.JoinPlayCommand.Execute(new JoinSessionRequest("127.0.0.1", hostPort, joinCode));
        clientB.JoinMigrationPort = clientBMigrationPort;
        clientB.JoinPlayCommand.Execute(new JoinSessionRequest("127.0.0.1", hostPort, joinCode));
        Assert.True(clientA.IsPlaying);
        Assert.True(clientB.IsPlaying);

        PumpAll(new[] { host, clientA, clientB }, () => host.NetworkPlayerCount == 3, frames: 600);

        // stopping the host hands the session over instead of ending it
        host.TogglePlayCommand.Execute(null);
        Assert.False(host.IsPlaying);
        Assert.Contains(
            host.ConsoleEntries,
            entry => entry.Message.Contains("Handed the session", StringComparison.Ordinal));

        // whichever client joined first becomes host; the chip and console follow it over
        PumpAll(new[] { clientA, clientB }, () =>
            clientA.NetworkMode == NetworkSessionMode.Host
            || clientB.NetworkMode == NetworkSessionMode.Host, frames: 6000);
        MainWindowViewModel newHost = clientA.NetworkMode == NetworkSessionMode.Host ? clientA : clientB;
        MainWindowViewModel remaining = ReferenceEquals(newHost, clientA) ? clientB : clientA;
        Assert.StartsWith("Hosting", newHost.NetworkStatusText);
        Assert.Contains(
            newHost.ConsoleEntries,
            entry => entry.Message.Contains("became host", StringComparison.Ordinal));

        PumpAll(new[] { newHost, remaining }, () => newHost.NetworkPlayerCount == 2, frames: 4000);
        Assert.Equal(NetworkSessionMode.Client, remaining.NetworkMode);
        Assert.True(remaining.IsPlaying);
        Assert.Equal("Hosting · 2 players", newHost.NetworkStatusText);

        StopIfPlaying(clientB);
        StopIfPlaying(clientA);
    }

    [Fact]
    public void MigrationFailureReturnsToEditModeWithTheReason()
    {
        using TempAssetProject project = new();
        string scenePath = WriteNetworkScene(project);

        // occupying the migration port makes the client's own host startup fail, so migration fails
        using System.Net.Sockets.UdpClient blocker = new(0);
        System.Net.IPEndPoint blockerEndPoint = (System.Net.IPEndPoint)blocker.Client.LocalEndPoint!;
        int blockedMigrationPort = blockerEndPoint.Port;

        MainWindowViewModel host = OpenScene(scenePath);
        MainWindowViewModel client = OpenScene(scenePath);

        int hostPort = TestPorts.ReserveUdpPort();
        host.HostPort = hostPort;
        host.HostPlayCommand.Execute(null);
        string joinCode = host.HostJoinCodeText!;

        client.JoinMigrationPort = blockedMigrationPort;
        client.JoinPlayCommand.Execute(new JoinSessionRequest("127.0.0.1", hostPort, joinCode));
        Assert.True(client.IsPlaying);

        PumpAll(new[] { host, client }, () => host.NetworkPlayerCount == 2, frames: 600);

        host.TogglePlayCommand.Execute(null);
        PumpAll(new[] { client }, () => !client.IsPlaying, frames: 6000);

        Assert.Equal(NetworkSessionMode.Offline, client.NetworkMode);
        Assert.Contains(client.ConsoleEntries, entry =>
            entry.Severity == EditorConsoleSeverity.Error &&
            entry.Message.Contains("Network session ended", StringComparison.Ordinal));

        StopIfPlaying(host);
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

        string sceneDirectory = Path.Combine(project.AssetsPath, "scenes");
        Directory.CreateDirectory(sceneDirectory);
        string fullPath = Path.Combine(sceneDirectory, "main.scene");
        File.WriteAllText(fullPath, SceneSerializer.Serialize(document));
        return fullPath;
    }

    private static MainWindowViewModel OpenScene(string scenePath)
    {
        FakeSceneFileDialog dialog = new();
        MainWindowViewModel viewModel = new(dialog);
        dialog.OpenPath = scenePath;
        viewModel.OpenSceneCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        return viewModel;
    }

    private static void PumpAll(IReadOnlyList<MainWindowViewModel> viewModels, Func<bool> done, int frames)
    {
        for (int frame = 0; frame < frames && !done(); frame++)
        {
            foreach (MainWindowViewModel viewModel in viewModels)
            {
                viewModel.AdvancePlay(FrameSeconds);
            }

            Thread.Sleep(2);
        }

        Assert.True(done(), "timed out waiting for the editor sessions");
    }

    private static void StopIfPlaying(MainWindowViewModel viewModel)
    {
        if (viewModel.IsPlaying)
        {
            viewModel.TogglePlayCommand.Execute(null);
        }
    }
}
