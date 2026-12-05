using LiteNetLib;
using LiteNetLib.Utils;

namespace LuauEngine.Networking;

public sealed class NetworkHost : IDisposable
{
    private const int LengthPrefixBytes = 2;

    private readonly EventBasedNetListener _listener = new();
    private readonly Dictionary<int, NetPeer> _peers = new();
    private readonly NetworkSettings _settings;
    private NetManager? _manager;

    public NetworkHost()
        : this(new NetworkSettings())
    {
    }

    public NetworkHost(NetworkSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        _settings = settings;
        _listener.ConnectionRequestEvent += HandleConnectionRequest;
        _listener.PeerConnectedEvent += peer =>
        {
            _peers[peer.Id] = peer;
            PeerConnected?.Invoke(peer.Id);
        };
        _listener.PeerDisconnectedEvent += (peer, disconnectInfo) =>
        {
            _peers.Remove(peer.Id);
            PeerDisconnected?.Invoke(peer.Id, NetworkDisconnectMapper.Map(disconnectInfo));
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

    public event Action<int, NetworkDisconnectReason>? PeerDisconnected;

    public event Action<int, byte[]>? MessageReceived;

    public bool IsRunning { get; private set; }

    public IReadOnlyCollection<int> PeerIds => _peers.Keys;

    private string ConnectionKey { get; set; } = string.Empty;

    private int ProtocolVersion { get; set; }

    public void Start(int port, string connectionKey, int protocolVersion)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("The network host is already running.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(connectionKey);
        ConnectionKey = connectionKey;
        ProtocolVersion = protocolVersion;
        _manager = CreateManager();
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

    public int? GetRoundTripTimeMs(int peerId)
    {
        return _peers.TryGetValue(peerId, out var peer) ? peer.RoundTripTime : null;
    }

    public void Kick(int peerId)
    {
        if (!_peers.TryGetValue(peerId, out var peer) || _manager == null)
        {
            throw new InvalidOperationException($"Network peer {peerId} is not connected.");
        }

        _manager.DisconnectPeer(peer, new[] { (byte)NetworkDisconnectReasonByte.Kicked });
    }

    public void Stop()
    {
        if (_manager != null && _peers.Count > 0)
        {
            _manager.DisconnectAll(new[] { (byte)NetworkDisconnectReasonByte.HostShutdown });
        }

        _manager?.Stop();
        _manager = null;
        _peers.Clear();
        IsRunning = false;
    }

    public void Dispose()
    {
        Stop();
    }

    private NetManager CreateManager()
    {
        return new NetManager(_listener)
        {
            DisconnectTimeout = _settings.DisconnectTimeoutMs,
            PingInterval = _settings.PingIntervalMs,
            MaxConnectAttempts = _settings.MaxConnectAttempts,
            ReconnectDelay = _settings.ReconnectDelayMs
        };
    }

    private void HandleConnectionRequest(ConnectionRequest request)
    {
        if (!request.Data.TryGetString(out var connectionKey) ||
            !request.Data.TryGetInt(out var protocolVersion))
        {
            request.Reject(new[] { (byte)NetworkDisconnectReasonByte.Rejected });
            return;
        }

        if (connectionKey != ConnectionKey)
        {
            request.Reject(new[] { (byte)NetworkDisconnectReasonByte.Rejected });
            return;
        }

        if (protocolVersion != ProtocolVersion)
        {
            request.Reject(new[] { (byte)NetworkDisconnectReasonByte.ProtocolMismatch });
            return;
        }

        request.Accept();
    }
}
