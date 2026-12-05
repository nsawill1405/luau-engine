using LiteNetLib;

namespace LuauEngine.Networking;

public sealed partial class NetworkClient : INetworkClientTransport
{
    private readonly EventBasedNetListener _listener = new();
    private readonly NetworkSettings _settings;
    private NetManager? _manager;
    private NetPeer? _serverPeer;
    private string _connectionKey = string.Empty;
    private int _protocolVersion;

    public NetworkClient()
        : this(new NetworkSettings())
    {
    }

    public NetworkClient(NetworkSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        _settings = settings;
        _listener.PeerConnectedEvent += HandleTransportConnected;
        _listener.PeerDisconnectedEvent += (peer, disconnectInfo) =>
        {
            // events left in the queue after the session ended belong to the old session
            if (!IsRunning)
            {
                return;
            }

            EndSession(NetworkDisconnectMapper.Map(disconnectInfo));
        };
        _listener.NetworkReceiveEvent += HandleTransportReceive;
        _natListener.NatIntroductionSuccess += HandleIntroductionSuccess;
    }

    public event Action? Connected;

    public event Action<NetworkDisconnectReason>? Disconnected;

    public event Action<byte[]>? MessageReceived;

    public event Action<NetworkSessionState>? StateChanged;

    public bool IsConnected { get; private set; }

    public bool IsRunning { get; private set; }

    public bool IsEncrypted => _settings.IsEncrypted;

    public NetworkSessionState State { get; private set; } = NetworkSessionState.Idle;

    public NetworkDisconnectReason? LastDisconnectReason { get; private set; }

    public int? RoundTripTimeMs => _serverPeer?.RoundTripTime;

    public Guid MemberToken { get; private set; }

    // lets tests tamper with or replay sealed frames on the wire
    internal Func<byte[], byte[]>? OutgoingFrameFilter { get; set; }

    public void Connect(string host, int port, string connectionKey, int protocolVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionKey);
        var manager = StartSession(connectionKey, protocolVersion);
        MemberToken = MemberTokens.Generate();
        manager.Connect(host, port, CreateConnectionData());
    }

    public void Poll()
    {
        _manager?.PollEvents();
        PollIntroduction();
        ExpireStalledHandshake();
    }

    public void Send(byte[] payload)
    {
        SendPayload(payload, SessionDeliveryKind.ReliableOrdered);
    }

    public void SendSequenced(byte[] payload)
    {
        SendPayload(payload, SessionDeliveryKind.Sequenced);
    }

    public void Stop()
    {
        var hadActiveSession = State != NetworkSessionState.Idle;
        ResetSession();
        if (!hadActiveSession)
        {
            return;
        }

        LastDisconnectReason = NetworkDisconnectReason.LocalStop;
        SetState(NetworkSessionState.Idle);
        Disconnected?.Invoke(NetworkDisconnectReason.LocalStop);
    }

    public void Dispose()
    {
        Stop();
    }

    private void SendPayload(byte[] payload, SessionDeliveryKind deliveryKind)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (_serverPeer == null || !IsConnected)
        {
            throw new InvalidOperationException("The network client is not connected.");
        }

        if (_cipher == null)
        {
            var plaintextFrame = SecureFrames.CreatePlaintextFrame(payload);
            _serverPeer.Send(plaintextFrame, SecureFrames.ToDeliveryMethod(deliveryKind));
            return;
        }

        var frame = SecureFrames.CreateDataFrame(_cipher.Seal(payload, deliveryKind));
        var outgoingFrame = OutgoingFrameFilter?.Invoke(frame) ?? frame;
        _serverPeer.Send(outgoingFrame, SecureFrames.ToDeliveryMethod(deliveryKind));
    }

    private NetManager StartSession(string connectionKey, int protocolVersion)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("The network client is already running.");
        }

        var manager = CreateManager();
        if (!manager.Start())
        {
            throw new InvalidOperationException("Could not start the network client.");
        }

        _manager = manager;
        _connectionKey = connectionKey;
        _protocolVersion = protocolVersion;
        IsRunning = true;
        LastDisconnectReason = null;
        SetState(NetworkSessionState.Connecting);
        return manager;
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

    private void MarkConnected()
    {
        IsConnected = true;
        SetState(NetworkSessionState.Connected);
        Connected?.Invoke();
    }

    private void EndSession(NetworkDisconnectReason reason)
    {
        ResetSession();
        LastDisconnectReason = reason;
        SetState(NetworkSessionState.Idle);
        Disconnected?.Invoke(reason);
    }

    private void ResetSession()
    {
        _manager?.Stop();
        _manager = null;
        _serverPeer = null;
        IsConnected = false;
        IsRunning = false;
        ClearHandshake();
        ClearIntroduction();
    }

    private void SetState(NetworkSessionState state)
    {
        if (State == state)
        {
            return;
        }

        State = state;
        StateChanged?.Invoke(state);
    }
}
