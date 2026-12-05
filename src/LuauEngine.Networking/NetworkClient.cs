using LiteNetLib;
using LiteNetLib.Utils;

namespace LuauEngine.Networking;

public sealed class NetworkClient : IDisposable
{
    private readonly EventBasedNetListener _listener = new();
    private readonly NetworkSettings _settings;
    private NetManager? _manager;
    private NetPeer? _serverPeer;

    public NetworkClient()
        : this(new NetworkSettings())
    {
    }

    public NetworkClient(NetworkSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        _settings = settings;
        _listener.PeerConnectedEvent += peer =>
        {
            _serverPeer = peer;
            IsConnected = true;
            SetState(NetworkSessionState.Connected);
            Connected?.Invoke();
        };
        _listener.PeerDisconnectedEvent += (peer, disconnectInfo) =>
        {
            HandleRemoteDisconnected(NetworkDisconnectMapper.Map(disconnectInfo));
        };
        _listener.NetworkReceiveEvent += (peer, reader, channel, deliveryMethod) =>
        {
            var payload = reader.GetBytesWithLength();
            reader.Recycle();
            if (payload != null)
            {
                MessageReceived?.Invoke(payload);
            }
        };
    }

    public event Action? Connected;

    public event Action<NetworkDisconnectReason>? Disconnected;

    public event Action<byte[]>? MessageReceived;

    public event Action<NetworkSessionState>? StateChanged;

    public bool IsConnected { get; private set; }

    public bool IsRunning { get; private set; }

    public NetworkSessionState State { get; private set; } = NetworkSessionState.Idle;

    public NetworkDisconnectReason? LastDisconnectReason { get; private set; }

    public int? RoundTripTimeMs => _serverPeer?.RoundTripTime;

    public void Connect(string host, int port, string connectionKey, int protocolVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionKey);
        if (IsRunning)
        {
            throw new InvalidOperationException("The network client is already running.");
        }

        _manager = CreateManager();
        if (!_manager.Start())
        {
            throw new InvalidOperationException("Could not start the network client.");
        }

        IsRunning = true;
        LastDisconnectReason = null;
        SetState(NetworkSessionState.Connecting);
        var connectionData = new NetDataWriter();
        connectionData.Put(connectionKey);
        connectionData.Put(protocolVersion);
        _manager.Connect(host, port, connectionData);
    }

    public void Poll()
    {
        _manager?.PollEvents();
    }

    public void Send(byte[] payload)
    {
        SendPayload(payload, DeliveryMethod.ReliableOrdered);
    }

    public void SendSequenced(byte[] payload)
    {
        SendPayload(payload, DeliveryMethod.Sequenced);
    }

    private void SendPayload(byte[] payload, DeliveryMethod deliveryMethod)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (_serverPeer == null)
        {
            throw new InvalidOperationException("The network client is not connected.");
        }

        var writer = new NetDataWriter();
        writer.PutBytesWithLength(payload);
        _serverPeer.Send(writer, deliveryMethod);
    }

    public void Stop()
    {
        var hadActiveSession = State != NetworkSessionState.Idle;
        _manager?.Stop();
        _manager = null;
        _serverPeer = null;
        IsConnected = false;
        IsRunning = false;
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

    private void HandleRemoteDisconnected(NetworkDisconnectReason reason)
    {
        _manager?.Stop();
        _manager = null;
        _serverPeer = null;
        IsConnected = false;
        IsRunning = false;
        LastDisconnectReason = reason;
        SetState(NetworkSessionState.Idle);
        Disconnected?.Invoke(reason);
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
