using System.Diagnostics;
using System.Net;
using LiteNetLib;

namespace LuauEngine.Networking;

public sealed class NatIntroducer : IDisposable
{
    public static readonly TimeSpan DefaultRegistrationTimeout = TimeSpan.FromSeconds(30);

    private readonly EventBasedNetListener _listener = new();
    private readonly EventBasedNatPunchListener _natListener = new();
    private readonly Dictionary<string, HostRegistration> _registrations = new();
    private readonly TimeSpan _registrationTimeout;
    private NetManager? _manager;

    public NatIntroducer()
        : this(DefaultRegistrationTimeout)
    {
    }

    public NatIntroducer(TimeSpan registrationTimeout)
    {
        if (registrationTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(registrationTimeout));
        }

        _registrationTimeout = registrationTimeout;
        // the introducer only relays addresses and never holds a game session
        _listener.ConnectionRequestEvent += request => request.Reject();
        _natListener.NatIntroductionRequest += HandleIntroductionRequest;
    }

    public bool IsRunning => _manager != null;

    public int Port => _manager?.LocalPort ?? 0;

    public int RegisteredRoomCount => _registrations.Count;

    public int IntroductionCount { get; private set; }

    // port 0 lets the os pick a free port; read Port afterwards for the one it chose
    public void Start(int port)
    {
        if (_manager != null)
        {
            throw new InvalidOperationException("The introducer is already running.");
        }

        var manager = new NetManager(_listener)
        {
            NatPunchEnabled = true
        };
        manager.NatPunchModule.Init(_natListener);
        if (!manager.Start(port))
        {
            throw new InvalidOperationException($"Could not start an introducer on port {port}.");
        }

        _manager = manager;
    }

    public void Poll()
    {
        if (_manager == null)
        {
            return;
        }

        _manager.PollEvents();
        _manager.NatPunchModule.PollEvents();
        RemoveExpiredRegistrations();
    }

    public void Stop()
    {
        _manager?.Stop();
        _manager = null;
        _registrations.Clear();
    }

    public void Dispose()
    {
        Stop();
    }

    private void HandleIntroductionRequest(IPEndPoint localEndPoint, IPEndPoint remoteEndPoint, string token)
    {
        if (!IntroducerTokens.TryParse(token, out var role, out var roomId))
        {
            return;
        }

        if (role == IntroducerRole.Host)
        {
            _registrations[roomId] = new HostRegistration(localEndPoint, remoteEndPoint, Stopwatch.GetTimestamp());
            return;
        }

        IntroduceClient(roomId, localEndPoint, remoteEndPoint, token);
    }

    private void IntroduceClient(string roomId, IPEndPoint clientInternal, IPEndPoint clientExternal, string token)
    {
        if (_manager == null || !_registrations.TryGetValue(roomId, out var registration))
        {
            return;
        }

        if (IsExpired(registration))
        {
            _registrations.Remove(roomId);
            return;
        }

        // the client's token goes to both sides so the client can match the punch to its request
        _manager.NatPunchModule.NatIntroduce(
            registration.InternalEndPoint,
            registration.ExternalEndPoint,
            clientInternal,
            clientExternal,
            token);
        IntroductionCount++;
    }

    private void RemoveExpiredRegistrations()
    {
        var expiredRooms = _registrations
            .Where(pair => IsExpired(pair.Value))
            .Select(pair => pair.Key)
            .ToList();
        foreach (var roomId in expiredRooms)
        {
            _registrations.Remove(roomId);
        }
    }

    private bool IsExpired(HostRegistration registration)
    {
        return Stopwatch.GetElapsedTime(registration.RefreshedAt) > _registrationTimeout;
    }

    private sealed record HostRegistration(IPEndPoint InternalEndPoint, IPEndPoint ExternalEndPoint, long RefreshedAt);
}
