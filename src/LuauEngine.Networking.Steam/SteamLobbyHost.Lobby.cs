namespace LuauEngine.Networking.Steam;

public sealed partial class SteamLobbyHost
{
    private bool _awaitingLobby;
    private bool _lobbyDataWritten;

    public event Action<ulong>? LobbyCreated;

    public event Action<string>? LobbyFailed;

    // zero until Steam has created the lobby
    public ulong LobbyId { get; private set; }

    public void Start(int protocolVersion)
    {
        BeginRunning(protocolVersion);
        _awaitingLobby = true;
        _backend!.CreateLobby(_options.Visibility, _options.MaxMembers);
    }

    // a migrated host keeps the old lobby; it may only own it once the old host or a member hands it over
    internal void StartAsSuccessor(ulong lobbyId, int protocolVersion)
    {
        BeginRunning(protocolVersion);
        LobbyId = lobbyId;
        TryWriteLobbyData();
    }

    public void PrepareHandOver(MigrationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (_backend == null || LobbyId == 0)
        {
            return;
        }

        // Steam would pick some member as owner when we leave, so the plan's first successor gets it now
        var localSteamId = _backend.LocalSteamId;
        var successor = plan.Successors
            .Select(member => member.Endpoint)
            .FirstOrDefault(endpoint =>
                endpoint?.Kind == NetworkEndpointKind.Steam && endpoint.SteamId != localSteamId);
        if (successor != null)
        {
            _backend.SetLobbyOwner(LobbyId, successor.SteamId);
        }
    }

    private void HandleLobbyCreated(ulong lobbyId, bool succeeded)
    {
        if (!_awaitingLobby)
        {
            return;
        }

        _awaitingLobby = false;
        if (!succeeded)
        {
            LobbyFailed?.Invoke("Steam could not create a lobby.");
            return;
        }

        LobbyId = lobbyId;
        TryWriteLobbyData();
        LobbyCreated?.Invoke(lobbyId);
    }

    private void TryWriteLobbyData()
    {
        if (_backend == null || LobbyId == 0 || _lobbyDataWritten)
        {
            return;
        }

        // only the owner may write lobby data, and a successor waits until ownership reaches it
        if (_backend.GetLobbyOwner(LobbyId) != _backend.LocalSteamId)
        {
            return;
        }

        SteamLobbyData.Write(_backend, LobbyId, _protocolVersion, _options.SceneName);
        _lobbyDataWritten = true;
    }

    private void StopLobby(ISteamBackend backend)
    {
        if (LobbyId != 0)
        {
            backend.LeaveLobby(LobbyId);
        }

        LobbyId = 0;
        _awaitingLobby = false;
        _lobbyDataWritten = false;
    }
}
