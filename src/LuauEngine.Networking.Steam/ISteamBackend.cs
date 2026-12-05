namespace LuauEngine.Networking.Steam;

// the few Steamworks calls the transports need, so tests can swap in a fake Steam with several users
internal interface ISteamBackend : IDisposable
{
    event Action<ulong, bool>? LobbyCreated;

    event Action<ulong, bool>? LobbyEntered;

    event Action<ulong>? LobbyJoinRequested;

    event Action<SteamConnectionStatus>? ConnectionStatusChanged;

    ulong LocalSteamId { get; }

    string PersonaName { get; }

    // delivers queued Steam callbacks on the calling thread, which is where the events above fire
    void RunCallbacks();

    void CreateLobby(SteamLobbyVisibility visibility, int maxMembers);

    void JoinLobby(ulong lobbyId);

    void LeaveLobby(ulong lobbyId);

    string GetLobbyData(ulong lobbyId, string key);

    bool SetLobbyData(ulong lobbyId, string key, string value);

    IReadOnlyList<ulong> GetLobbyMembers(ulong lobbyId);

    ulong GetLobbyOwner(ulong lobbyId);

    bool SetLobbyOwner(ulong lobbyId, ulong newOwnerSteamId);

    void OpenInviteOverlay(ulong lobbyId);

    uint CreateListenSocket();

    void CloseListenSocket(uint listenSocket);

    uint ConnectP2P(ulong remoteSteamId);

    bool AcceptConnection(uint connection);

    void CloseConnection(uint connection, int endReason, bool linger);

    bool SendMessage(uint connection, byte[] payload, bool reliable);

    IReadOnlyList<byte[]> ReceiveMessages(uint connection);

    int? GetPingMs(uint connection);
}
