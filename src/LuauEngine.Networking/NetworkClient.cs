using LiteNetLib;
using LiteNetLib.Utils;

namespace LuauEngine.Networking;

public sealed class NetworkClient : IDisposable
{
    private readonly EventBasedNetListener _listener = new();
    private NetManager? _manager;
    private NetPeer? _serverPeer;

    public NetworkClient()
    {
        _listener.PeerConnectedEvent += peer =>
        {
            _serverPeer = peer;
            IsConnected = true;
            Connected?.Invoke();
        };
        _listener.PeerDisconnectedEvent += (peer, disconnectInfo) =>
        {
            _serverPeer = null;
            IsConnected = false;
            Disconnected?.Invoke();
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

    public event Action? Disconnected;

    public event Action<byte[]>? MessageReceived;

    public bool IsConnected { get; private set; }

    public bool IsRunning { get; private set; }

    public void Connect(string host, int port, string connectionKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionKey);
        if (IsRunning)
        {
            throw new InvalidOperationException("The network client is already running.");
        }

        _manager = new NetManager(_listener);
        if (!_manager.Start())
        {
            throw new InvalidOperationException("Could not start the network client.");
        }

        IsRunning = true;
        _manager.Connect(host, port, connectionKey);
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
        _manager?.Stop();
        _manager = null;
        _serverPeer = null;
        var wasConnected = IsConnected;
        IsConnected = false;
        IsRunning = false;
        if (wasConnected)
        {
            Disconnected?.Invoke();
        }
    }

    public void Dispose()
    {
        Stop();
    }
}
