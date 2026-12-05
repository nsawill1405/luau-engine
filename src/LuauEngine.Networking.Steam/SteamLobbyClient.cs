using System.Diagnostics;
using System.Security.Cryptography;

namespace LuauEngine.Networking.Steam;

// joins a Steam lobby, checks its metadata, and talks to the lobby's host over a P2P socket
public sealed partial class SteamLobbyClient : INetworkClientTransport
{
    private const int MemberTokenBytes = 16;

    private readonly SteamPlatform _platform;
    private readonly NetworkSettings _settings;
    private readonly bool _canBecomeHost;
    private ISteamBackend? _backend;
    private SteamPeerConnection? _link;
    private bool _helloSent;
    private ulong _pendingLobbyId;
    private long _joinStartedAt;
    private int _protocolVersion;
    private bool _lobbyHandedToHost;

    public SteamLobbyClient(SteamPlatform platform, NetworkSettings settings, bool canBecomeHost)
    {
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(settings);
        settings.Validate();
        _platform = platform;
        _settings = settings;
        _canBecomeHost = canBecomeHost;
    }

    public event Action? Connected;

    public event Action<byte[]>? MessageReceived;

    public event Action<NetworkDisconnectReason>? Disconnected;

    public event Action<NetworkSessionState>? StateChanged;

    public NetworkSessionState State { get; private set; } = NetworkSessionState.Idle;

    public bool IsConnected { get; private set; }

    public bool IsRunning { get; private set; }

    public NetworkDisconnectReason? LastDisconnectReason { get; private set; }

    public Guid MemberToken { get; private set; }

    public int? RoundTripTimeMs => IsConnected && _link != null ? _backend?.GetPingMs(_link.Connection) : null;

    // zero until the lobby is entered
    public ulong LobbyId { get; private set; }

    public ulong HostSteamId { get; private set; }

    internal NetworkSettings Settings => _settings;

    internal int ProtocolVersion => _protocolVersion;

    public void JoinLobby(ulong lobbyId, int protocolVersion)
    {
        if (lobbyId == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lobbyId), "A Steam lobby id cannot be zero.");
        }

        if (IsRunning)
        {
            throw new InvalidOperationException("The Steam lobby client is already running.");
        }

        var backend = EnsureBackend();
        LeaveCurrentLobby();
        _protocolVersion = protocolVersion;
        MemberToken = new Guid(RandomNumberGenerator.GetBytes(MemberTokenBytes));
        _pendingLobbyId = lobbyId;
        BeginSession();
        backend.JoinLobby(lobbyId);
    }

    public void Poll()
    {
        if (_backend == null)
        {
            return;
        }

        _backend.RunCallbacks();
        ReceiveMessages();
        ExpireStalledJoin();
    }

    public void Send(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        SendFrame(SteamFrames.WriteReliable(payload), reliable: true);
    }

    public void SendSequenced(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        RequireConnected();
        var sequence = _link!.NextSendSequence();
        SendFrame(SteamFrames.WriteSequenced(sequence, payload), reliable: false);
    }

    public void Stop()
    {
        var hadActiveSession = State != NetworkSessionState.Idle;
        ResetSession();
        LeaveCurrentLobby();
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
        if (_backend != null)
        {
            _backend.LobbyEntered -= HandleLobbyEntered;
            _backend.ConnectionStatusChanged -= HandleConnectionStatusChanged;
            _backend = null;
        }
    }

    private ISteamBackend EnsureBackend()
    {
        if (_backend != null)
        {
            return _backend;
        }

        var backend = _platform.Backend;
        backend.LobbyEntered += HandleLobbyEntered;
        backend.ConnectionStatusChanged += HandleConnectionStatusChanged;
        _backend = backend;
        return backend;
    }

    private void BeginSession()
    {
        IsRunning = true;
        LastDisconnectReason = null;
        _joinStartedAt = Stopwatch.GetTimestamp();
        SetState(NetworkSessionState.Connecting);
    }

    private void ConnectTo(ulong hostSteamId)
    {
        HostSteamId = hostSteamId;
        _helloSent = false;
        var connection = _backend!.ConnectP2P(hostSteamId);
        _link = new SteamPeerConnection(connection, hostSteamId);
    }

    private void SendFrame(byte[] frame, bool reliable)
    {
        RequireConnected();
        var limit = reliable ? SteamFrames.MaxReliableMessageBytes : SteamFrames.MaxUnreliableMessageBytes;
        if (frame.Length > limit)
        {
            throw new ArgumentException($"A Steam message cannot exceed {limit} bytes.", nameof(frame));
        }

        _backend!.SendMessage(_link!.Connection, frame, reliable);
    }

    private void RequireConnected()
    {
        if (!IsConnected || _link == null || _backend == null)
        {
            throw new InvalidOperationException("The network client is not connected.");
        }
    }

    private void MarkConnected()
    {
        IsConnected = true;
        SetState(NetworkSessionState.Connected);
        Connected?.Invoke();
    }

    private void EndSession(NetworkDisconnectReason reason)
    {
        // the lobby seat stays so a migration can still reach the next host through it
        ResetSession();
        LastDisconnectReason = reason;
        SetState(NetworkSessionState.Idle);
        Disconnected?.Invoke(reason);
    }

    private void ResetSession()
    {
        if (_link != null)
        {
            _backend?.CloseConnection(_link.Connection, SteamEndReasons.LocalStop, linger: true);
        }

        _link = null;
        _helloSent = false;
        _pendingLobbyId = 0;
        IsConnected = false;
        IsRunning = false;
    }

    private void LeaveCurrentLobby()
    {
        if (LobbyId != 0 && !_lobbyHandedToHost)
        {
            _backend?.LeaveLobby(LobbyId);
        }

        LobbyId = 0;
        HostSteamId = 0;
        _lobbyHandedToHost = false;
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
