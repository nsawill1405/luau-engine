namespace LuauEngine.Networking;

// what replication and migration need from a client transport connected to one host
public interface INetworkClientTransport : IDisposable
{
    event Action<byte[]>? MessageReceived;

    event Action<NetworkDisconnectReason>? Disconnected;

    event Action<NetworkSessionState>? StateChanged;

    NetworkSessionState State { get; }

    bool IsConnected { get; }

    bool IsRunning { get; }

    int? RoundTripTimeMs { get; }

    NetworkDisconnectReason? LastDisconnectReason { get; }

    Guid MemberToken { get; }

    void Poll();

    void Stop();

    void Send(byte[] payload);

    void SendSequenced(byte[] payload);
}
