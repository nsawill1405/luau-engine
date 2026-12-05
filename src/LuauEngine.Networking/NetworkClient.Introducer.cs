using System.Diagnostics;
using System.Net;
using LiteNetLib;

namespace LuauEngine.Networking;

public sealed partial class NetworkClient
{
    private readonly EventBasedNatPunchListener _natListener = new();
    private IPEndPoint? _introducerEndPoint;
    private string _introductionToken = string.Empty;
    private long _introductionStartedAt;
    private long _lastIntroductionRequest;

    public bool IsAwaitingIntroduction => _introducerEndPoint != null;

    public void ConnectThroughIntroducer(
        string introducerHost,
        int introducerPort,
        string connectionKey,
        int protocolVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(introducerHost);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionKey);
        var joinCode = RequireIntroducerJoinCode();
        var introducerEndPoint = NetUtils.MakeEndPoint(introducerHost, introducerPort);
        var manager = StartSession(connectionKey, protocolVersion);
        MemberToken = MemberTokens.Generate();
        BeginIntroduction(manager, introducerEndPoint, joinCode);
    }

    // joins a successor that registered with the same introducer room, keeping our member token
    internal void ReconnectThroughIntroducerAsMember(string introducerHost, int introducerPort)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(introducerHost);
        var joinCode = RequireIntroducerJoinCode();
        var introducerEndPoint = NetUtils.MakeEndPoint(introducerHost, introducerPort);
        var manager = StartSession(_connectionKey, _protocolVersion);
        BeginIntroduction(manager, introducerEndPoint, joinCode);
    }

    private JoinCode RequireIntroducerJoinCode()
    {
        if (_settings.JoinCode is not { } joinCode)
        {
            throw new InvalidOperationException("Connecting through an introducer requires a join code.");
        }

        return joinCode;
    }

    private void BeginIntroduction(NetManager manager, IPEndPoint introducerEndPoint, JoinCode joinCode)
    {
        manager.NatPunchEnabled = true;
        manager.NatPunchModule.Init(_natListener);
        _introducerEndPoint = introducerEndPoint;
        _introductionToken = IntroducerTokens.CreateClientToken(joinCode.RoomId);
        _introductionStartedAt = Stopwatch.GetTimestamp();
        SendIntroductionRequest();
    }

    private void PollIntroduction()
    {
        if (_manager == null || _introducerEndPoint == null)
        {
            return;
        }

        _manager.NatPunchModule.PollEvents();
        if (_introducerEndPoint == null)
        {
            return;
        }

        var timeout = TimeSpan.FromMilliseconds(_settings.IntroductionTimeoutMs);
        if (Stopwatch.GetElapsedTime(_introductionStartedAt) > timeout)
        {
            EndSession(NetworkDisconnectReason.IntroductionFailed);
            return;
        }

        // requests ride on plain udp so they are repeated in case one gets lost
        var retryDelay = TimeSpan.FromMilliseconds(_settings.ReconnectDelayMs);
        if (Stopwatch.GetElapsedTime(_lastIntroductionRequest) >= retryDelay)
        {
            SendIntroductionRequest();
        }
    }

    private void SendIntroductionRequest()
    {
        if (_manager == null || _introducerEndPoint == null)
        {
            return;
        }

        _manager.NatPunchModule.SendNatIntroduceRequest(_introducerEndPoint, _introductionToken);
        _lastIntroductionRequest = Stopwatch.GetTimestamp();
    }

    private void HandleIntroductionSuccess(IPEndPoint targetEndPoint, NatAddressType addressType, string token)
    {
        // punches arrive on both the internal and external address so only the first one is used
        var isOurIntroduction = _introducerEndPoint != null && token == _introductionToken;
        if (!isOurIntroduction || _manager == null)
        {
            return;
        }

        _introducerEndPoint = null;
        _manager.Connect(targetEndPoint, CreateConnectionData());
    }

    private void ClearIntroduction()
    {
        _introducerEndPoint = null;
        _introductionToken = string.Empty;
        _introductionStartedAt = 0;
        _lastIntroductionRequest = 0;
    }
}
