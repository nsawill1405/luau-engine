using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Networking.Steam;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// editor Steam flows against the fake Steam network; nothing here starts the real Steam client
public sealed class EditorSteamTests
{
    private const double FrameSeconds = 1.0 / 60.0;

    private const string IdleScript = """
        local Script = {}

        function Script:fixed_update(dt)
        end

        return Script
        """;

    [Fact]
    public void SteamItemsAreDisabledWhenTheEditorHasNoSteamSetup()
    {
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog());

        Assert.False(viewModel.CanUseSteam);
        Assert.False(viewModel.HostOnSteamCommand.CanExecute(null));
        Assert.False(viewModel.OpenSteamJoinDialogCommand.CanExecute(null));
        Assert.False(viewModel.InviteSteamFriendsCommand.CanExecute(null));
        Assert.Equal("Steam is not set up in this editor.", viewModel.SteamStatusText);
    }

    [Fact]
    public void UnavailableSteamDisablesTheItemsAfterTheFirstTry()
    {
        int starts = 0;
        string reason = "Steam is not running or not logged in.";
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog(), steamPlatformFactory: () =>
        {
            starts++;
            return SteamPlatform.Unavailable(SteamSettings.SpacewarAppId, reason);
        });

        Assert.True(viewModel.HostOnSteamCommand.CanExecute(null));
        Assert.Equal(0, starts);
        Assert.Equal("Steam starts the first time you use a Steam item.", viewModel.SteamStatusText);

        viewModel.HostOnSteamCommand.Execute(null);
        viewModel.JoinSteamLobby(42);

        Assert.Equal(1, starts);
        Assert.False(viewModel.IsPlaying);
        Assert.False(viewModel.HostOnSteamCommand.CanExecute(null));
        Assert.False(viewModel.OpenSteamJoinDialogCommand.CanExecute(null));
        Assert.Equal(reason, viewModel.SteamStatusText);
        Assert.Contains(viewModel.ConsoleEntries, entry =>
            entry.Severity == EditorConsoleSeverity.Error && entry.Message.Contains(reason, StringComparison.Ordinal));
    }

    [Fact]
    public void HostInviteAndJoinShowSteamInTheChip()
    {
        using TempAssetProject project = new();
        string scenePath = WriteNetworkScene(project);
        FakeSteamNetwork network = new();
        SteamPlatform? hostPlatform = null;
        MainWindowViewModel host = OpenScene(scenePath, () => hostPlatform = network.CreatePlatform("Host"));
        MainWindowViewModel friend = OpenScene(scenePath, () => network.CreatePlatform("Friend"));

        host.HostOnSteamCommand.Execute(null);
        Assert.True(host.IsPlaying);
        Assert.False(host.InviteSteamFriendsCommand.CanExecute(null));
        Pump(new[] { host }, () => host.SteamLobbyId is not null);
        ulong lobbyId = host.SteamLobbyId!.Value;

        Assert.Equal("Steam · Hosting · 1 player", host.NetworkStatusText);
        Assert.Equal("Steam lobby id: " + lobbyId, host.SteamLobbyIdText);
        Assert.Equal("Signed in to Steam as Host.", host.SteamStatusText);
        Assert.Contains(host.ConsoleEntries, entry =>
            entry.Message.Contains("Lobby id: " + lobbyId, StringComparison.Ordinal));
        Assert.True(host.InviteSteamFriendsCommand.CanExecute(null));
        host.InviteSteamFriendsCommand.Execute(null);
        Assert.Equal(new[] { lobbyId }, FakeSteamNetwork.UserOf(hostPlatform!).InviteOverlayLobbies);

        friend.OpenSteamJoinDialogCommand.Execute(null);
        Assert.True(friend.SteamJoinDialogOpen);
        friend.SteamJoinLobbyText = "not a lobby";
        friend.ConfirmSteamJoinCommand.Execute(null);
        Assert.True(friend.SteamJoinDialogOpen);
        Assert.False(friend.IsPlaying);
        friend.SteamJoinLobbyText = lobbyId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        friend.ConfirmSteamJoinCommand.Execute(null);
        Assert.False(friend.SteamJoinDialogOpen);
        Assert.True(friend.IsPlaying);

        Pump(new[] { host, friend }, () => host.NetworkPlayerCount == 2 && friend.NetworkPingMs is not null);
        Assert.Equal("Steam · Hosting · 2 players", host.NetworkStatusText);
        Assert.Equal("Steam · Client · 20 ms", friend.NetworkStatusText);
        Assert.Equal(host.SteamLobbyIdText, friend.SteamLobbyIdText);

        friend.ShutdownSteam();
        host.ShutdownSteam();
        Assert.Equal("Offline", host.NetworkStatusText);
        Assert.Null(host.SteamLobbyIdText);
    }

    [Fact]
    public void AcceptedInvitesAndLaunchArgumentsJoinTheLobby()
    {
        using TempAssetProject project = new();
        string scenePath = WriteNetworkScene(project);
        FakeSteamNetwork network = new();
        SteamPlatform? friendPlatform = null;
        MainWindowViewModel host = OpenScene(scenePath, () => network.CreatePlatform("Host"));
        MainWindowViewModel friend = OpenScene(scenePath, () => friendPlatform = network.CreatePlatform("Friend"));
        MainWindowViewModel launched = OpenScene(scenePath, () => network.CreatePlatform("Launched"));
        host.HostOnSteamCommand.Execute(null);
        Pump(new[] { host }, () => host.SteamLobbyId is not null);
        ulong lobbyId = host.SteamLobbyId!.Value;

        // the friend's editor already started Steam, then accepts an invite from the Steam overlay
        friend.OpenSteamJoinDialogCommand.Execute(null);
        friend.CancelSteamJoinCommand.Execute(null);
        FakeSteamNetwork.UserOf(friendPlatform!).SimulateJoinRequest(lobbyId);
        Assert.False(friend.IsPlaying);
        friend.PollSteam();
        Assert.True(friend.IsPlaying);
        Assert.Equal(NetworkSessionMode.Client, friend.NetworkMode);

        string lobbyText = lobbyId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        launched.HandleLaunchArguments(new[] { "+connect_lobby", lobbyText });
        Assert.True(launched.IsPlaying);

        Pump(new[] { host, friend, launched }, () => host.NetworkPlayerCount == 3);
        launched.ShutdownSteam();
        friend.ShutdownSteam();
        host.ShutdownSteam();
    }

    private static void Pump(IReadOnlyList<MainWindowViewModel> viewModels, Func<bool> done)
    {
        for (int frame = 0; frame < 600 && !done(); frame++)
        {
            foreach (MainWindowViewModel viewModel in viewModels)
            {
                viewModel.AdvancePlay(FrameSeconds);
            }

            Thread.Sleep(2);
        }

        Assert.True(done(), "timed out waiting for the Steam editor sessions");
    }

    private static MainWindowViewModel OpenScene(string scenePath, Func<SteamPlatform> steamPlatformFactory)
    {
        FakeSceneFileDialog dialog = new();
        MainWindowViewModel viewModel = new(dialog, steamPlatformFactory: steamPlatformFactory);
        dialog.OpenPath = scenePath;
        viewModel.OpenSceneCommand.ExecuteAsync(null).GetAwaiter().GetResult();
        return viewModel;
    }

    private static string WriteNetworkScene(TempAssetProject project)
    {
        project.WriteAsset("scripts/idle.luau", IdleScript);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        Assert.True(assets.TryGetId("assets/scripts/idle.luau", out AssetId scriptId));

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

        string sceneFolder = Path.Combine(project.AssetsPath, "scenes");
        Directory.CreateDirectory(sceneFolder);
        string fullPath = Path.Combine(sceneFolder, "main.scene");
        File.WriteAllText(fullPath, SceneSerializer.Serialize(document));
        return fullPath;
    }
}
