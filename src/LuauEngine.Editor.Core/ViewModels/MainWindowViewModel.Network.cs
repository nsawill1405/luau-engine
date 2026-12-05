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
            if (NetworkMode == NetworkSessionMode.Host)
            {
                string players = NetworkPlayerCount == 1 ? "1 player" : NetworkPlayerCount + " players";
                return "Hosting · " + players;
            }

            if (NetworkMode == NetworkSessionMode.Client)
            {
                return NetworkPingMs.HasValue ? $"Client · {NetworkPingMs.Value} ms" : "Client";
            }

            return "Offline";
        }
    }

    public bool IsNetworkActive => NetworkMode != NetworkSessionMode.Offline;
}
