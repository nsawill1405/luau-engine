namespace LuauEngine.Networking;

// what replication, snapshots and migration need from a host transport; peer ids are session-local
public interface INetworkHostTransport : IDisposable
{
    event Action<int>? PeerConnected;

    event Action<int, NetworkDisconnectReason>? PeerDisconnected;

    event Action<int, byte[]>? MessageReceived;

    bool IsRunning { get; }

    IReadOnlyCollection<int> PeerIds { get; }

    void Poll();

    void Send(int peerId, byte[] payload);

    void SendSequenced(int peerId, byte[] payload);

    void Broadcast(byte[] payload);

    // sends one reliable payload to every peer and polls until each one has it or the timeout runs out
    void BroadcastAndFlush(byte[] payload, TimeSpan timeout);

    int GetMaxSequencedPayloadSize(int peerId);

    int? GetRoundTripTimeMs(int peerId);

    NetworkMember? GetMember(int peerId);

    // called right before a host leaves with migration so the transport can point outsiders at the successor
    void PrepareHandOver(MigrationPlan plan);

    void Kick(int peerId);

    void Stop();
}
