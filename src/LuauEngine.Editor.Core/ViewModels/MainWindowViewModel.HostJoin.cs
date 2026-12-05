using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Gameplay;
using LuauEngine.Networking;

namespace LuauEngine.Editor.Core.ViewModels;

// host and join flow for networked play: the host always uses the encrypted transport with a fresh
// join code on the default port; joining validates the code with JoinCode.TryParse before connecting
public partial class MainWindowViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NetworkStatusText))]
    private int networkPlayerCount;

    [ObservableProperty]
    private string? hostJoinCodeText;

    // tests set 0 (the os picks a free port) or a reserved port so they never collide with a real editor
    [ObservableProperty]
    private int hostPort = NetworkPlayOptions.DefaultPort;

    // the port this editor listens on when a migration makes it the host; null or zero opts out
    [ObservableProperty]
    private int? joinMigrationPort = NetworkPlayOptions.DefaultPort + 1;

    public string HostButtonText => IsPlaying && NetworkMode == Models.NetworkSessionMode.Host ? "Stop" : "Host";

    [ObservableProperty]
    private bool joinDialogOpen;

    [ObservableProperty]
    private string joinAddress = "127.0.0.1";

    [ObservableProperty]
    private string joinPortText = NetworkPlayOptions.DefaultPort.ToString();

    [ObservableProperty]
    private string joinCodeText = string.Empty;

    [RelayCommand]
    private void OpenJoinDialog()
    {
        JoinDialogOpen = true;
    }

    [RelayCommand]
    private void CancelJoin()
    {
        JoinDialogOpen = false;
    }

    [RelayCommand]
    private void ConfirmJoin()
    {
        if (!int.TryParse(JoinPortText, out int port))
        {
            LogError("Join failed: the port is not a number.");
            return;
        }

        bool wasPlaying = IsPlaying;
        JoinPlay(new JoinSessionRequest(JoinAddress, port, JoinCodeText));
        if (IsPlaying && !wasPlaying)
        {
            JoinDialogOpen = false;
        }
    }

    [RelayCommand]
    private void HostPlay()
    {
        if (IsPlaying)
        {
            StopPlay();
            return;
        }

        JoinCode joinCode = JoinCode.Generate();
        NetworkPlayerTemplate? template = NetworkPlayerTemplate.Extract(Document);
        NetworkPlayOptions options = NetworkPlayOptions.Host(HostPort, joinCode, template);
        TryStartPlay(options);
        if (!IsPlaying)
        {
            return;
        }

        NetworkMode = Models.NetworkSessionMode.Host;
        NetworkPlayerCount = 1;
        HostJoinCodeText = joinCode.ToDisplayString();
        int boundPort = playSession?.HostPort ?? HostPort;
        LogInfo("Hosting on port " + boundPort + ". Join code: " + joinCode.ToDisplayString());
    }

    // returns false with a console error when the inputs are invalid, so the join dialog can stay open
    [RelayCommand]
    private void JoinPlay(JoinSessionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (IsPlaying)
        {
            StopPlay();
        }

        if (!JoinCode.TryParse(request.JoinCode, out JoinCode? joinCode))
        {
            LogError("Join failed: the join code is not valid.");
            return;
        }

        if (string.IsNullOrWhiteSpace(request.Address))
        {
            LogError("Join failed: the address is empty.");
            return;
        }

        if (request.Port <= 0 || request.Port > 65535)
        {
            LogError("Join failed: the port must be between 1 and 65535.");
            return;
        }

        NetworkPlayerTemplate? template = NetworkPlayerTemplate.Extract(Document);
        int? migrationPort = JoinMigrationPort is > 0 ? JoinMigrationPort.Value : null;
        NetworkPlayOptions options = NetworkPlayOptions.Client(
            request.Address.Trim(), request.Port, joinCode, template, migrationPort);
        TryStartPlay(options);
        if (!IsPlaying)
        {
            return;
        }

        NetworkMode = Models.NetworkSessionMode.Client;
        LogInfo("Joining " + request.Address.Trim() + ":" + request.Port + ".");
    }

    private void RefreshNetworkStatus()
    {
        if (playSession is null)
        {
            return;
        }

        // host migration: the session switched modes in place, so the chip and console follow it
        if (playSession.NetworkMode == LuauEngine.Gameplay.NetworkPlayMode.Host &&
            NetworkMode != Models.NetworkSessionMode.Host)
        {
            NetworkMode = Models.NetworkSessionMode.Host;
            NetworkPingMs = null;
            NetworkPlayerCount = (playSession.HostPeerCount ?? 0) + 1;
            string unchanged = IsSteamSession ? "The Steam lobby is unchanged." : "The join code is unchanged.";
            LogInfo("The host left; this session became host. " + unchanged);
        }

        if (NetworkMode == Models.NetworkSessionMode.Client)
        {
            NetworkPingMs = playSession.NetworkPingMs;
        }

        if (NetworkMode == Models.NetworkSessionMode.Host && playSession.HostPeerCount is not null)
        {
            NetworkPlayerCount = playSession.HostPeerCount.Value + 1;
        }

        RefreshSteamStatus();
    }

    internal void ResetNetworkStatus()
    {
        NetworkMode = Models.NetworkSessionMode.Offline;
        NetworkPingMs = null;
        NetworkPlayerCount = 0;
        HostJoinCodeText = null;
        ResetSteamStatus();
    }
}

// what the join dialog collects; kept as a plain type so tests never touch avalonia types
public sealed record JoinSessionRequest(string Address, int Port, string JoinCode);
