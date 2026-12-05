namespace LuauEngine.Networking.Steam;

internal enum SteamConnectionState
{
    None,
    Connecting,
    Connected,
    ClosedByPeer,
    ProblemDetected
}

// one connection status change; listenSocket is non-zero for connections arriving at our listen socket
internal sealed record SteamConnectionStatus(
    uint Connection,
    ulong RemoteSteamId,
    uint ListenSocket,
    SteamConnectionState State,
    int EndReason);
