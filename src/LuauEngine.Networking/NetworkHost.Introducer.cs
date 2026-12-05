using System.Diagnostics;
using System.Net;
using LiteNetLib;

namespace LuauEngine.Networking;

public sealed partial class NetworkHost
{
    // well inside the introducer's default registration timeout so one lost refresh is harmless
    private static readonly TimeSpan IntroducerRefreshInterval = TimeSpan.FromSeconds(10);

    private readonly EventBasedNatPunchListener _natListener = new();
    private IPEndPoint? _introducerEndPoint;
    private string? _introducerHost;
    private int _introducerPort;
    private long _lastIntroducerRefresh;

    public bool IsRegisteredWithIntroducer => _introducerEndPoint != null;

    public void RegisterWithIntroducer(string host, int port)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        if (!IsRunning || _manager == null)
        {
            throw new InvalidOperationException("Start the network host before registering with an introducer.");
        }

        if (_settings.JoinCode == null)
        {
            throw new InvalidOperationException("Registering with an introducer requires a join code.");
        }

        _introducerEndPoint = NetUtils.MakeEndPoint(host, port);
        _introducerHost = host;
        _introducerPort = port;
        _manager.NatPunchEnabled = true;
        _manager.NatPunchModule.Init(_natListener);
        SendIntroducerRegistration();
    }

    private void PollIntroducer()
    {
        if (_manager == null || _introducerEndPoint == null)
        {
            return;
        }

        _manager.NatPunchModule.PollEvents();
        if (Stopwatch.GetElapsedTime(_lastIntroducerRefresh) >= IntroducerRefreshInterval)
        {
            SendIntroducerRegistration();
        }
    }

    private void SendIntroducerRegistration()
    {
        if (_manager == null || _introducerEndPoint == null || _settings.JoinCode == null)
        {
            return;
        }

        var token = IntroducerTokens.CreateHostToken(_settings.JoinCode.RoomId);
        _manager.NatPunchModule.SendNatIntroduceRequest(_introducerEndPoint, token);
        _lastIntroducerRefresh = Stopwatch.GetTimestamp();
    }

    private void ClearIntroducer()
    {
        _introducerEndPoint = null;
        _introducerHost = null;
        _introducerPort = 0;
        _lastIntroducerRefresh = 0;
    }
}
