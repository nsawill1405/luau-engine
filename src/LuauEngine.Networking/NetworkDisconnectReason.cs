namespace LuauEngine.Networking;

public enum NetworkDisconnectReason
{
    LocalStop,
    Timeout,
    ConnectionFailed,
    Rejected,
    ProtocolMismatch,
    Kicked,
    HostShutdown,
    RemoteClosed,
    AuthenticationFailed,
    IntroductionFailed,
    MigrationFailed
}
