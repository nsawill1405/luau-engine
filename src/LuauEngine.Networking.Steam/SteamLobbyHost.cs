using System.Diagnostics;

namespace LuauEngine.Networking.Steam;

// hosts a session in a Steam lobby over P2P sockets; Steam relays and encrypts, so there is no join code
public sealed partial class SteamLobbyHost : INetworkHostTransport
{
    private readonly SteamPlatform _platform;
    private readonly SteamLobbyOptions _options;
    private readonly Dictionary<uint, SteamHostPeer> _connections = new();
    private readonly Dictionary<int, SteamHostPeer> _peers = new();
    private readonly List<int> _kickedPeerIds = new();
    private ISteamBackend? _backend;
    private uint _listenSocket;
    private int _nextPeerId = 1;
    private int _protocolVersion;
    private uint _lastFlushId;
    private HashSet<int>? _unflushedPeerIds;

    public SteamLobbyHost(SteamPlatform platform, SteamLobbyOptions options)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(options);
        _platform = platform;
        _options = options;
    }

    public event Action<int>? PeerConnected;

    public event Action<int, NetworkDisconnectReason>? PeerDisconnected;

    public event Action<int, byte[]>? MessageReceived;

    public bool IsRunning { get; private set; }

    public IReadOnlyCollection<int> PeerIds => _peers.Keys;

    internal int PendingConnectionCount => _connections.Count - _peers.Count;

    public void Poll()
    {
        if (!IsRunning || _backend == null)
        {
            return;
        }

        _backend.RunCallbacks();
        ReceiveMessages();
        RaiseKickedDisconnects();
        ExpireStalledHandshakes();
        TryWriteLobbyData();
    }

    public void Send(int peerId, byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        var peer = RequireReadyPeer(peerId);
        SendFrame(peer, SteamFrames.WriteReliable(payload), reliable: true);
    }

    public void SendSequenced(int peerId, byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        var peer = RequireReadyPeer(peerId);
        var sequence = peer.Link.NextSendSequence();
        SendFrame(peer, SteamFrames.WriteSequenced(sequence, payload), reliable: false);
    }

    public void Broadcast(byte[] payload)
    {
        foreach (var peerId in _peers.Keys.ToList())
        {
            Send(peerId, payload);
        }
    }

    public void BroadcastAndFlush(byte[] payload, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (!IsRunning || _peers.Count == 0)
        {
            return;
        }

        // Steam has no per-message delivery events, so each client answers the flush frame itself
        _lastFlushId++;
        var unflushedPeerIds = new HashSet<int>(_peers.Keys);
        _unflushedPeerIds = unflushedPeerIds;
        try
        {
            foreach (var peer in _peers.Values.ToList())
            {
                SendFrame(peer, SteamFrames.WriteFlush(_lastFlushId, payload), reliable: true);
            }

            var startedAt = Stopwatch.GetTimestamp();
            while (unflushedPeerIds.Count > 0 && Stopwatch.GetElapsedTime(startedAt) < timeout)
            {
                Poll();
                unflushedPeerIds.IntersectWith(_peers.Keys);
                Thread.Sleep(1);
            }
        }
        finally
        {
            _unflushedPeerIds = null;
        }
    }

    public int GetMaxSequencedPayloadSize(int peerId)
    {
        RequireReadyPeer(peerId);
        return SteamFrames.MaxUnreliableMessageBytes - SteamFrames.SequencedHeaderBytes;
    }

    public int? GetRoundTripTimeMs(int peerId)
    {
        if (_backend == null || !_peers.TryGetValue(peerId, out var peer))
        {
            return null;
        }

        return _backend.GetPingMs(peer.Link.Connection);
    }

    public NetworkMember? GetMember(int peerId)
    {
        if (!_peers.TryGetValue(peerId, out var peer))
        {
            return null;
        }

        var endpoint = peer.CanBecomeHost ? NetworkEndpoint.Steam(peer.Link.RemoteSteamId) : null;
        return new NetworkMember(peer.MemberToken, endpoint);
    }

    public void Kick(int peerId)
    {
        var peer = RequireReadyPeer(peerId);
        CloseConnection(peer, SteamEndReasons.Kicked);
        _peers.Remove(peerId);

        // liteNetLib reports a kick on the next poll, so this transport does the same
        _kickedPeerIds.Add(peerId);
    }

    public void Stop()
    {
        if (_backend != null)
        {
            foreach (var peer in _connections.Values)
            {
                _backend.CloseConnection(peer.Link.Connection, SteamEndReasons.HostShutdown, linger: true);
            }

            if (_listenSocket != 0)
            {
                _backend.CloseListenSocket(_listenSocket);
            }

            StopLobby(_backend);
            _backend.ConnectionStatusChanged -= HandleConnectionStatusChanged;
            _backend.LobbyCreated -= HandleLobbyCreated;
        }

        _connections.Clear();
        _peers.Clear();
        _kickedPeerIds.Clear();
        _listenSocket = 0;
        _backend = null;
        IsRunning = false;
    }

    public void Dispose()
    {
        Stop();
    }

    private void BeginRunning(int protocolVersion)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("The Steam lobby host is already running.");
        }

        var backend = _platform.Backend;
        _backend = backend;
        _protocolVersion = protocolVersion;
        backend.ConnectionStatusChanged += HandleConnectionStatusChanged;
        backend.LobbyCreated += HandleLobbyCreated;
        _listenSocket = backend.CreateListenSocket();
        IsRunning = true;
    }

    private void SendFrame(SteamHostPeer peer, byte[] frame, bool reliable)
    {
        var limit = reliable ? SteamFrames.MaxReliableMessageBytes : SteamFrames.MaxUnreliableMessageBytes;
        if (frame.Length > limit)
        {
            throw new ArgumentException($"A Steam message cannot exceed {limit} bytes.", nameof(frame));
        }

        _backend?.SendMessage(peer.Link.Connection, frame, reliable);
    }

    private SteamHostPeer RequireReadyPeer(int peerId)
    {
        if (!_peers.TryGetValue(peerId, out var peer))
        {
            throw new InvalidOperationException($"Network peer {peerId} is not connected.");
        }

        return peer;
    }
}
