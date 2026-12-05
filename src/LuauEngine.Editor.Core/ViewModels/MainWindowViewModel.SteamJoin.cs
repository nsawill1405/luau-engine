using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Networking.Steam;

namespace LuauEngine.Editor.Core.ViewModels;

// the small modal that takes a Steam lobby id typed or pasted by the player
public partial class MainWindowViewModel
{
    [ObservableProperty]
    private bool steamJoinDialogOpen;

    [ObservableProperty]
    private string steamJoinLobbyText = string.Empty;

    // opening the dialog starts Steam, so a missing Steam is reported before anything is typed
    [RelayCommand(CanExecute = nameof(CanUseSteam))]
    private void OpenSteamJoinDialog()
    {
        if (TryEnsureSteam(out _))
        {
            SteamJoinDialogOpen = true;
        }
    }

    [RelayCommand]
    private void CancelSteamJoin()
    {
        SteamJoinDialogOpen = false;
    }

    [RelayCommand]
    private void ConfirmSteamJoin()
    {
        if (!SteamLaunchArguments.TryParseLobbyId(SteamJoinLobbyText, out ulong lobbyId))
        {
            LogError("Join failed: the Steam lobby id must be a positive number.");
            return;
        }

        SteamJoinDialogOpen = false;
        JoinSteamLobby(lobbyId);
    }
}
