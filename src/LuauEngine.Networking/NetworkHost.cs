using LiteNetLib;
using LiteNetLib.Utils;

namespace LuauEngine.Networking;

public sealed class NetworkHost : IDisposable
{
    private const int LengthPrefixBytes = 2;

    private readonly EventBasedNetListener _listener = new();
    private readonly Dictionary<int, NetPeer> _peers = new();
    private NetManager? _manager;

    public NetworkHost()
    {
        _listener.ConnectionRequestEvent += request => request.AcceptIfKey(ConnectionKey);
        _listener.PeerConnectedEvent += peer =>
        {
            _peers[peer.Id] = peer;
            PeerConnected?.Invoke(peer.Id);
        };
        _listener.PeerDisconnectedEvent += (peer, disconnectInfo) =>
        {
            _peers.Remove(peer.Id);
            PeerDisconnected?.Invoke(peer.Id);
        };
        _listener.NetworkReceiveEvent += (peer, reader, channel, deliveryMethod) =>
        {
            var payload = reader.GetBytesWithLength();
            reader.Recycle();
            if (payload != null)
            {
                MessageReceived?.Invoke(peer.Id, payload);
            }
        };
    }

    public event Action<int>? PeerConnected;

    public event Action<int>? PeerDisconnected;

    public event Action<int, byte[]>? MessageReceived;

    public bool IsRunning { get; private set; }

    public IReadOnlyCollection<int> PeerIds => _peers.Keys;

    private string ConnectionKey { get; set; } = string.Empty;

    public void Start(int port, string connectionKey)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("The network host is already running.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(connectionKey);
        ConnectionKey = connectionKey;
        _manager = new NetManager(_listener);
        if (!_manager.Start(port))
        {
            throw new InvalidOperationException($"Could not start a network host on port {port}.");
        }

        IsRunning = true;
    }

    public void Poll()
    {
        _manager?.PollEvents();
    }

    public void Send(int peerId, byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (!_peers.TryGetValue(peerId, out var peer))
        {
            throw new InvalidOperationException($"Network peer {peerId} is not connected.");
        }

        var writer = new NetDataWriter();
        writer.PutBytesWithLength(payload);
        peer.Send(writer, DeliveryMethod.ReliableOrdered);
    }

    public void Broadcast(byte[] payload)
    {
        foreach (var peerId in _peers.Keys)
        {
            Send(peerId, payload);
        }
    }

    public void BroadcastSequenced(byte[] payload)
    {
        foreach (var peerId in _peers.Keys)
        {
            SendSequenced(peerId, payload);
        }
    }

    public void SendSequenced(int peerId, byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (!_peers.TryGetValue(peerId, out var peer))
        {
            throw new InvalidOperationException($"Network peer {peerId} is not connected.");
        }

        var writer = new NetDataWriter();
        writer.PutBytesWithLength(payload);
        peer.Send(writer, DeliveryMethod.Sequenced);
    }

    public int GetMaxSequencedPayloadSize(int peerId)
    {
        if (!_peers.TryGetValue(peerId, out var peer))
        {
            throw new InvalidOperationException($"Network peer {peerId} is not connected.");
        }

        return peer.GetMaxSinglePacketSize(DeliveryMethod.Sequenced) - LengthPrefixBytes;
    }

    public void Stop()
    {
        _manager?.Stop();
        _manager = null;
        _peers.Clear();
        IsRunning = false;
    }

    public void Dispose()
    {
        Stop();
    }
}
