using CommunityToolkit.Mvvm.ComponentModel;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NetworkStatusText))]
    [NotifyPropertyChangedFor(nameof(IsNetworkActive))]
    private NetworkSessionMode networkMode = NetworkSessionMode.Offline;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NetworkStatusText))]
    private int? networkPingMs;

    public string NetworkStatusText
    {
        get
        {
            string transportPrefix = IsSteamSession ? "Steam · " : string.Empty;
            if (NetworkMode == NetworkSessionMode.Host)
            {
                string players = NetworkPlayerCount == 1 ? "1 player" : NetworkPlayerCount + " players";
                return transportPrefix + "Hosting · " + players;
            }

            if (NetworkMode == NetworkSessionMode.Client)
            {
                string client = NetworkPingMs.HasValue ? $"Client · {NetworkPingMs.Value} ms" : "Client";
                return transportPrefix + client;
            }

            return "Offline";
        }
    }

    public bool IsNetworkActive => NetworkMode != NetworkSessionMode.Offline;
}
