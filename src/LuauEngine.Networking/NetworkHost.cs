using LiteNetLib;

namespace LuauEngine.Networking;

public sealed partial class NetworkHost : INetworkHostTransport
{
    private const int LengthPrefixBytes = 2;

    private readonly EventBasedNetListener _listener = new();
    private readonly Dictionary<int, NetPeer> _peers = new();
    private readonly Dictionary<int, HostHandshake> _pendingHandshakes = new();
    private readonly Dictionary<int, SessionCipher> _ciphers = new();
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
        _listener.PeerConnectedEvent += HandleTransportConnected;
        _listener.PeerDisconnectedEvent += HandleTransportDisconnected;
        _listener.NetworkReceiveEvent += HandleTransportReceive;
    }

    public event Action<int>? PeerConnected;

    public event Action<int, NetworkDisconnectReason>? PeerDisconnected;

    public event Action<int, byte[]>? MessageReceived;

    public event Action<NetworkDisconnectReason>? HandshakeFailed;

    public bool IsRunning { get; private set; }

    public bool IsEncrypted => _settings.IsEncrypted;

    // the port the socket actually bound, so Start(0, ...) can let the os pick; 0 while stopped
    public int Port => _manager?.LocalPort ?? 0;

    public IReadOnlyCollection<int> PeerIds => _peers.Keys;

    internal IReadOnlyCollection<int> PendingPeerIds => _pendingHandshakes.Keys;

    private string ConnectionKey { get; set; } = string.Empty;

    private int ProtocolVersion { get; set; }

    // port 0 lets the os pick a free port; read Port afterwards for the one it chose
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
        ExpireStalledHandshakes();
        PollIntroducer();
    }

    public void Send(int peerId, byte[] payload)
    {
        SendPayload(peerId, payload, SessionDeliveryKind.ReliableOrdered);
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
        SendPayload(peerId, payload, SessionDeliveryKind.Sequenced);
    }

    public int GetMaxSequencedPayloadSize(int peerId)
    {
        if (!_peers.TryGetValue(peerId, out var peer))
        {
            throw new InvalidOperationException($"Network peer {peerId} is not connected.");
        }

        var framingBytes = IsEncrypted ? SecureFrames.DataOverheadBytes : LengthPrefixBytes;
        return peer.GetMaxSinglePacketSize(DeliveryMethod.Sequenced) - framingBytes;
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
        var hasPeers = _peers.Count > 0 || _pendingHandshakes.Count > 0;
        if (_manager != null && hasPeers)
        {
            _manager.DisconnectAll(new[] { (byte)NetworkDisconnectReasonByte.HostShutdown });
        }

        _manager?.Stop();
        _manager = null;
        _peers.Clear();
        _pendingHandshakes.Clear();
        _members.Clear();
        foreach (var cipher in _ciphers.Values)
        {
            cipher.Dispose();
        }

        _ciphers.Clear();
        ClearIntroducer();
        IsRunning = false;
    }

    public void Dispose()
    {
        Stop();
    }

    private void SendPayload(int peerId, byte[] payload, SessionDeliveryKind deliveryKind)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (_pendingHandshakes.ContainsKey(peerId))
        {
            throw new InvalidOperationException($"Network peer {peerId} has not finished its handshake.");
        }

        if (!_peers.TryGetValue(peerId, out var peer))
        {
            throw new InvalidOperationException($"Network peer {peerId} is not connected.");
        }

        var frame = CreateFrame(peerId, payload, deliveryKind);
        peer.Send(frame, SecureFrames.ToDeliveryMethod(deliveryKind));
    }

    private byte[] CreateFrame(int peerId, byte[] payload, SessionDeliveryKind deliveryKind)
    {
        return _ciphers.TryGetValue(peerId, out var cipher)
            ? SecureFrames.CreateDataFrame(cipher.Seal(payload, deliveryKind))
            : SecureFrames.CreatePlaintextFrame(payload);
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
}
