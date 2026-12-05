using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Gameplay;
using LuauEngine.Networking.Steam;

namespace LuauEngine.Editor.Core.ViewModels;

// Steam co-op: Steam starts on first use, never at editor startup, and a failed start disables the
// Steam items with the reason in their tooltip instead of throwing
public partial class MainWindowViewModel
{
    private const string NoSteamFactoryReason = "Steam is not set up in this editor.";

    private readonly Func<SteamPlatform>? steamPlatformFactory;
    private SteamPlatform? steamPlatform;
    private ulong? pendingSteamInvite;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanUseSteam))]
    [NotifyPropertyChangedFor(nameof(SteamStatusText))]
    [NotifyCanExecuteChangedFor(nameof(HostOnSteamCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenSteamJoinDialogCommand))]
    [NotifyCanExecuteChangedFor(nameof(InviteSteamFriendsCommand))]
    private string? steamFailureReason;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NetworkStatusText))]
    private bool isSteamSession;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SteamLobbyIdText))]
    [NotifyCanExecuteChangedFor(nameof(InviteSteamFriendsCommand))]
    private ulong? steamLobbyId;

    public bool CanUseSteam => steamPlatformFactory is not null && SteamFailureReason is null;

    // the menu tooltip: why Steam is off, or who is signed in once it started
    public string SteamStatusText
    {
        get
        {
            if (steamPlatformFactory is null)
            {
                return NoSteamFactoryReason;
            }

            if (SteamFailureReason is not null)
            {
                return SteamFailureReason;
            }

            return steamPlatform is null
                ? "Steam starts the first time you use a Steam item."
                : "Signed in to Steam as " + steamPlatform.PersonaName + ".";
        }
    }

    // shown in the status chip tooltip because the invite overlay may not appear for apps Steam did not launch
    public string? SteamLobbyIdText => SteamLobbyId is { } lobbyId ? "Steam lobby id: " + lobbyId : null;

    public bool CanInviteSteamFriends => CanUseSteam && IsPlaying && IsSteamSession && SteamLobbyId is not null;

    [RelayCommand(CanExecute = nameof(CanUseSteam))]
    private void HostOnSteam()
    {
        if (IsPlaying)
        {
            StopPlay();
        }

        if (!TryEnsureSteam(out SteamPlatform? platform))
        {
            return;
        }

        SteamLobbyOptions lobby = new(SceneName: SceneFileName);
        NetworkPlayerTemplate? template = NetworkPlayerTemplate.Extract(Document);
        TryStartPlay(NetworkPlayOptions.SteamHost(platform, lobby, template));
        if (!IsPlaying)
        {
            return;
        }

        NetworkMode = Models.NetworkSessionMode.Host;
        IsSteamSession = true;
        NetworkPlayerCount = 1;
        LogInfo("Creating a friends-only Steam lobby as " + platform.PersonaName + ".");
    }

    [RelayCommand(CanExecute = nameof(CanInviteSteamFriends))]
    private void InviteSteamFriends()
    {
        if (steamPlatform is null || SteamLobbyId is not { } lobbyId)
        {
            return;
        }

        steamPlatform.OpenInviteOverlay(lobbyId);
        LogInfo("Opened the Steam invite overlay. If it does not appear, send your friend lobby id " + lobbyId + ".");
    }

    public void JoinSteamLobby(ulong lobbyId)
    {
        if (IsPlaying)
        {
            StopPlay();
        }

        if (!TryEnsureSteam(out SteamPlatform? platform))
        {
            return;
        }

        NetworkPlayerTemplate? template = NetworkPlayerTemplate.Extract(Document);
        TryStartPlay(NetworkPlayOptions.SteamClient(platform, lobbyId, template));
        if (!IsPlaying)
        {
            return;
        }

        NetworkMode = Models.NetworkSessionMode.Client;
        IsSteamSession = true;
        LogInfo("Joining Steam lobby " + lobbyId + ".");
    }

    // the window calls this on a timer so invites accepted in Steam reach an idle editor too
    public void PollSteam()
    {
        if (steamPlatform is null || !steamPlatform.IsAvailable)
        {
            return;
        }

        steamPlatform.Poll();
        if (pendingSteamInvite is not { } lobbyId)
        {
            return;
        }

        pendingSteamInvite = null;
        LogInfo("Accepted a Steam invite to lobby " + lobbyId + ".");
        JoinSteamLobby(lobbyId);
    }

    // Steam launches a game with +connect_lobby when an invite is accepted while it is closed
    public void HandleLaunchArguments(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        // a .scene path on the command line opens that scene, so a sample can be launched directly
        string? scenePathArgument = arguments.FirstOrDefault(
            argument => argument.EndsWith(SceneFileExtension, StringComparison.OrdinalIgnoreCase));
        if (scenePathArgument is not null)
        {
            OpenScenePath(Path.GetFullPath(scenePathArgument));
        }

        if (SteamLaunchArguments.TryGetConnectLobby(arguments, out ulong lobbyId))
        {
            JoinSteamLobby(lobbyId);
        }
    }

    public void ShutdownSteam()
    {
        if (IsPlaying)
        {
            StopPlay();
        }

        steamPlatform?.Dispose();
        steamPlatform = null;
    }

    private bool TryEnsureSteam([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out SteamPlatform? platform)
    {
        platform = steamPlatform;
        if (platform is not null)
        {
            return true;
        }

        if (!CanUseSteam)
        {
            LogError("Steam is unavailable: " + SteamStatusText);
            return false;
        }

        SteamPlatform started = steamPlatformFactory!();
        if (!started.IsAvailable)
        {
            SteamFailureReason = started.FailureReason ?? "Steam failed to start.";
            started.Dispose();
            LogError("Steam is unavailable: " + SteamFailureReason);
            return false;
        }

        // the event can fire inside a play tick, so the join waits for the next PollSteam
        started.LobbyJoinRequested += lobbyId => pendingSteamInvite = lobbyId;
        steamPlatform = started;
        platform = started;
        OnPropertyChanged(nameof(SteamStatusText));
        LogInfo("Steam started for app " + started.AppId + " as " + started.PersonaName + ".");
        return true;
    }

    private void RefreshSteamStatus()
    {
        if (playSession is null || !IsSteamSession || SteamLobbyId is not null)
        {
            return;
        }

        ulong lobbyId = playSession.SteamLobbyId;
        if (lobbyId == 0)
        {
            return;
        }

        SteamLobbyId = lobbyId;
        if (NetworkMode == Models.NetworkSessionMode.Host)
        {
            LogInfo("Steam lobby ready. Lobby id: " + lobbyId + ". Use Invite Friends… or send the id to a friend.");
        }
    }

    private void ResetSteamStatus()
    {
        IsSteamSession = false;
        SteamLobbyId = null;
    }
}
