using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using LuauEngine.Networking.Steam;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class EditorSteamUiTests
{
    [AvaloniaFact]
    public void NetworkMenuShowsSteamItemsWithTheReasonWhenSteamIsMissing()
    {
        SteamPlatform unavailable = SteamPlatform.Unavailable(SteamSettings.SpacewarAppId, "Steam is not running.");
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog(), steamPlatformFactory: () => unavailable);
        MainWindow window = HeadlessEditorWindow.Show(viewModel, 1280, 800);
        EditorMenuBar menuBar = window.GetVisualDescendants().OfType<EditorMenuBar>().Single();
        MenuItem hostOnSteam = menuBar.FindControl<MenuItem>("HostOnSteamItem")!;
        MenuItem invite = menuBar.FindControl<MenuItem>("InviteSteamFriendsItem")!;
        MenuItem joinLobby = menuBar.FindControl<MenuItem>("JoinSteamLobbyItem")!;

        Assert.Equal("Host on Steam", hostOnSteam.Header);
        Assert.Equal("Invite Friends…", invite.Header);
        Assert.Equal("Join Steam Lobby…", joinLobby.Header);
        Assert.True(hostOnSteam.Command!.CanExecute(null));
        Assert.False(invite.Command!.CanExecute(null));

        hostOnSteam.Command.Execute(null);

        Assert.False(hostOnSteam.Command.CanExecute(null));
        Assert.False(joinLobby.Command!.CanExecute(null));
        Assert.Equal("Steam is not running.", ToolTip.GetTip(hostOnSteam));
        Assert.True(ToolTip.GetShowOnDisabled(joinLobby));
        window.Close();
    }
}
