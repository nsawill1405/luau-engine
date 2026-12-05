namespace LuauEngine.Networking.Steam;

// Steam leaves close reasons 1000 to 1999 to the application, so the engine's reasons live there
internal static class SteamEndReasons
{
    public const int LocalStop = 1000;
    public const int Rejected = 1001;
    public const int ProtocolMismatch = 1002;
    public const int Kicked = 1003;
    public const int HostShutdown = 1004;

    public static NetworkDisconnectReason FromStatus(SteamConnectionStatus status, bool wasConnected)
    {
        if (status.State == SteamConnectionState.ClosedByPeer)
        {
            return FromClosedByPeer(status.EndReason);
        }

        // a connection that worked and then went quiet is a lost peer; one that never worked just failed
        return wasConnected ? NetworkDisconnectReason.Timeout : NetworkDisconnectReason.ConnectionFailed;
    }

    private static NetworkDisconnectReason FromClosedByPeer(int endReason)
    {
        return endReason switch
        {
            Rejected => NetworkDisconnectReason.Rejected,
            ProtocolMismatch => NetworkDisconnectReason.ProtocolMismatch,
            Kicked => NetworkDisconnectReason.Kicked,
            HostShutdown => NetworkDisconnectReason.HostShutdown,
            _ => NetworkDisconnectReason.RemoteClosed
        };
    }
}
