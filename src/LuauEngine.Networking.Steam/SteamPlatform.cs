namespace LuauEngine.Networking.Steam;

// one initialized Steam client for this process; an unavailable platform carries the reason instead
public sealed class SteamPlatform : IDisposable
{
    private readonly ISteamBackend? _backend;

    internal SteamPlatform(ISteamBackend backend, uint appId)
    {
        ArgumentNullException.ThrowIfNull(backend);
        _backend = backend;
        AppId = appId;
        _backend.LobbyJoinRequested += HandleLobbyJoinRequested;
    }

    private SteamPlatform(uint appId, string failureReason)
    {
        AppId = appId;
        FailureReason = failureReason;
    }

    // fires when the player accepts an invite or joins a friend's lobby from the Steam friends list
    public event Action<ulong>? LobbyJoinRequested;

    public uint AppId { get; }

    public bool IsAvailable => _backend != null && !IsDisposed;

    public string? FailureReason { get; }

    public bool IsDisposed { get; private set; }

    public ulong LocalSteamId => Backend.LocalSteamId;

    public string PersonaName => Backend.PersonaName;

    internal ISteamBackend Backend
    {
        get
        {
            if (_backend == null || IsDisposed)
            {
                throw new InvalidOperationException(FailureReason ?? "Steam is not available.");
            }

            return _backend;
        }
    }

    public static SteamPlatform Initialize(SteamSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var backend = SteamworksBackend.TryInitialize(settings.AppId, out var failureReason);
        return backend == null
            ? Unavailable(settings.AppId, failureReason)
            : new SteamPlatform(backend, settings.AppId);
    }

    public static SteamPlatform Unavailable(uint appId, string failureReason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(failureReason);
        return new SteamPlatform(appId, failureReason);
    }

    // pumps Steam callbacks; the transports call this from their own Poll as well
    public void Poll()
    {
        if (IsAvailable)
        {
            _backend!.RunCallbacks();
        }
    }

    public void OpenInviteOverlay(ulong lobbyId)
    {
        Backend.OpenInviteOverlay(lobbyId);
    }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        IsDisposed = true;
        if (_backend != null)
        {
            _backend.LobbyJoinRequested -= HandleLobbyJoinRequested;
            _backend.Dispose();
        }
    }

    private void HandleLobbyJoinRequested(ulong lobbyId)
    {
        LobbyJoinRequested?.Invoke(lobbyId);
    }
}
