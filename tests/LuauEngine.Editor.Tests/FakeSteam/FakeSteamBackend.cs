using LuauEngine.Networking.Steam;

namespace LuauEngine.Editor.Tests;

// one fake Steam user; like the real client, nothing it reports fires until RunCallbacks
internal sealed partial class FakeSteamBackend : ISteamBackend
{
    private const int FakePingMs = 20;

    private readonly FakeSteamNetwork _network;
    private readonly Queue<Action> _callbacks = new();
    private readonly HashSet<uint> _listenSockets = new();
    private readonly Dictionary<uint, FakeSteamConnection> _connections = new();

    public FakeSteamBackend(FakeSteamNetwork network, ulong steamId, string personaName)
    {
        _network = network;
        LocalSteamId = steamId;
        PersonaName = personaName;
    }

    public event Action<ulong, bool>? LobbyCreated;

    public event Action<ulong, bool>? LobbyEntered;

    public event Action<ulong>? LobbyJoinRequested;

    public event Action<SteamConnectionStatus>? ConnectionStatusChanged;

    public ulong LocalSteamId { get; }

    public string PersonaName { get; }

    public bool IsCrashed { get; private set; }

    public bool IsDisposed { get; private set; }

    public bool FailLobbyCreation { get; set; }

    public List<ulong> InviteOverlayLobbies { get; } = new();

    public List<(ulong LobbyId, ulong NewOwner)> OwnerChanges { get; } = new();

    public int ListenSocketCount => _listenSockets.Count;

    public void RunCallbacks()
    {
        while (!IsCrashed && _callbacks.Count > 0)
        {
            _callbacks.Dequeue()();
        }
    }

    public void SimulateJoinRequest(ulong lobbyId)
    {
        _callbacks.Enqueue(() => LobbyJoinRequested?.Invoke(lobbyId));
    }

    public void CreateLobby(SteamLobbyVisibility visibility, int maxMembers)
    {
        if (FailLobbyCreation)
        {
            _callbacks.Enqueue(() => LobbyCreated?.Invoke(0, false));
            return;
        }

        var lobby = _network.CreateLobby(LocalSteamId, visibility, maxMembers);
        _callbacks.Enqueue(() => LobbyCreated?.Invoke(lobby.Id, true));
        _callbacks.Enqueue(() => LobbyEntered?.Invoke(lobby.Id, true));
    }

    public void JoinLobby(ulong lobbyId)
    {
        var canJoin = _network.Lobbies.TryGetValue(lobbyId, out var lobby) && lobby.Members.Count < lobby.MaxMembers;
        if (canJoin && !lobby!.Members.Contains(LocalSteamId))
        {
            lobby.Members.Add(LocalSteamId);
        }

        _callbacks.Enqueue(() => LobbyEntered?.Invoke(lobbyId, canJoin));
    }

    public void LeaveLobby(ulong lobbyId)
    {
        if (_network.Lobbies.TryGetValue(lobbyId, out var lobby) && lobby.Members.Contains(LocalSteamId))
        {
            _network.RemoveLobbyMember(lobby, LocalSteamId);
        }
    }

    public string GetLobbyData(ulong lobbyId, string key)
    {
        var hasValue = _network.Lobbies.TryGetValue(lobbyId, out var lobby) && lobby.Data.ContainsKey(key);
        return hasValue ? lobby!.Data[key] : string.Empty;
    }

    public bool SetLobbyData(ulong lobbyId, string key, string value)
    {
        if (!_network.Lobbies.TryGetValue(lobbyId, out var lobby) || lobby.OwnerSteamId != LocalSteamId)
        {
            return false;
        }

        lobby.Data[key] = value;
        return true;
    }

    public IReadOnlyList<ulong> GetLobbyMembers(ulong lobbyId)
    {
        return _network.Lobbies.TryGetValue(lobbyId, out var lobby) ? lobby.Members.ToList() : Array.Empty<ulong>();
    }

    public ulong GetLobbyOwner(ulong lobbyId)
    {
        return _network.Lobbies.TryGetValue(lobbyId, out var lobby) ? lobby.OwnerSteamId : 0;
    }

    public bool SetLobbyOwner(ulong lobbyId, ulong newOwnerSteamId)
    {
        var isOwner = _network.Lobbies.TryGetValue(lobbyId, out var lobby) && lobby.OwnerSteamId == LocalSteamId;
        if (!isOwner || !lobby!.Members.Contains(newOwnerSteamId))
        {
            return false;
        }

        lobby.OwnerSteamId = newOwnerSteamId;
        OwnerChanges.Add((lobbyId, newOwnerSteamId));
        return true;
    }

    public void OpenInviteOverlay(ulong lobbyId)
    {
        InviteOverlayLobbies.Add(lobbyId);
    }

    public void Dispose()
    {
        IsDisposed = true;
    }

    public void MarkCrashed()
    {
        IsCrashed = true;
        _callbacks.Clear();
        foreach (var connection in _connections.Values.ToList())
        {
            if (connection.Peer is { IsClosed: false } peer)
            {
                peer.Owner.QueueStatus(peer, SteamConnectionState.ProblemDetected, 0);
            }

            connection.IsClosed = true;
        }

        _connections.Clear();
        _listenSockets.Clear();
    }

    private void QueueStatus(FakeSteamConnection connection, SteamConnectionState state, int endReason)
    {
        var status = new SteamConnectionStatus(
            connection.Handle,
            connection.RemoteSteamId,
            connection.ListenSocket,
            state,
            endReason);
        _callbacks.Enqueue(() => ConnectionStatusChanged?.Invoke(status));
    }
}
