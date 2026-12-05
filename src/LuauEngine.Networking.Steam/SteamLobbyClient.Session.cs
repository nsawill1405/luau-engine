using System.Diagnostics;

namespace LuauEngine.Networking.Steam;

public sealed partial class SteamLobbyClient
{
    // joins a successor host as the same member, keeping the lobby seat and the member token
    internal void ReconnectAsMember(ulong hostSteamId)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("The Steam lobby client is already running.");
        }

        if (LobbyId == 0 || _backend == null)
        {
            throw new InvalidOperationException("Reconnecting needs the lobby this client already sits in.");
        }

        BeginSession();

        // the plan decides the host, so a member Steam picked as owner after a timeout passes it on
        var localSteamId = _backend.LocalSteamId;
        if (_backend.GetLobbyOwner(LobbyId) == localSteamId && hostSteamId != localSteamId)
        {
            _backend.SetLobbyOwner(LobbyId, hostSteamId);
        }

        ConnectTo(hostSteamId);
    }

    internal void CancelMemberAttempt()
    {
        if (State == NetworkSessionState.Idle)
        {
            return;
        }

        ResetSession();
        LastDisconnectReason = NetworkDisconnectReason.LocalStop;
        SetState(NetworkSessionState.Idle);
        Disconnected?.Invoke(NetworkDisconnectReason.LocalStop);
    }

    // the new host on this machine now owns our lobby seat, so stopping the client must not leave it
    internal void ReleaseLobbyToHost()
    {
        _lobbyHandedToHost = true;
    }

    internal void ReportMigrationFailed()
    {
        if (IsRunning)
        {
            ResetSession();
            SetState(NetworkSessionState.Idle);
        }

        LastDisconnectReason = NetworkDisconnectReason.MigrationFailed;
        Disconnected?.Invoke(NetworkDisconnectReason.MigrationFailed);
    }

    private void HandleLobbyEntered(ulong lobbyId, bool succeeded)
    {
        if (_pendingLobbyId == 0 || lobbyId != _pendingLobbyId)
        {
            return;
        }

        _pendingLobbyId = 0;
        if (!succeeded)
        {
            EndSession(NetworkDisconnectReason.ConnectionFailed);
            return;
        }

        LobbyId = lobbyId;
        var problem = SteamLobbyData.Check(_backend!, lobbyId, _protocolVersion);
        if (problem != null)
        {
            LeaveCurrentLobby();
            EndSession(problem.Value);
            return;
        }

        ConnectTo(_backend!.GetLobbyOwner(lobbyId));
    }

    private void HandleConnectionStatusChanged(SteamConnectionStatus status)
    {
        if (_link == null || status.Connection != _link.Connection)
        {
            return;
        }

        if (status.State == SteamConnectionState.Connected && !_helloSent)
        {
            // the host only counts us once this hello shows a matching protocol and our member token
            _helloSent = true;
            var hello = SteamFrames.WriteHello(_protocolVersion, MemberToken, _canBecomeHost);
            _backend!.SendMessage(_link.Connection, hello, reliable: true);
            return;
        }

        var isClosed = status.State is SteamConnectionState.ClosedByPeer or SteamConnectionState.ProblemDetected;
        if (!isClosed)
        {
            return;
        }

        // the close can be reported before the last messages are read, and one of them may be HostLeaving
        var closedLink = _link;
        ReceiveMessages();
        if (ReferenceEquals(_link, closedLink))
        {
            EndSession(SteamEndReasons.FromStatus(status, wasConnected: IsConnected));
        }
    }

    private void ReceiveMessages()
    {
        while (_link != null)
        {
            var link = _link;
            var frames = _backend!.ReceiveMessages(link.Connection);
            if (frames.Count == 0)
            {
                return;
            }

            foreach (var frame in frames)
            {
                // a handler can end the session, and frames after that belong to nobody
                if (!ReferenceEquals(_link, link))
                {
                    return;
                }

                HandleFrame(link, frame);
            }
        }
    }

    private void HandleFrame(SteamPeerConnection link, byte[] frame)
    {
        if (frame.Length == 0)
        {
            return;
        }

        if (!IsConnected)
        {
            if (frame[0] == SteamFrames.AcceptedType)
            {
                MarkConnected();
            }

            return;
        }

        if (frame[0] == SteamFrames.ReliableType)
        {
            MessageReceived?.Invoke(frame[SteamFrames.TypeBytes..]);
            return;
        }

        if (SteamFrames.TryReadCounterFrame(frame, SteamFrames.SequencedType, out var sequence, out var payload))
        {
            if (link.TryAcceptSequence(sequence))
            {
                MessageReceived?.Invoke(payload);
            }

            return;
        }

        if (SteamFrames.TryReadCounterFrame(frame, SteamFrames.FlushType, out var flushId, out var flushedPayload))
        {
            // answer first so the host hears back even if this payload ends the session
            _backend!.SendMessage(link.Connection, SteamFrames.WriteFlushAck(flushId), reliable: true);
            MessageReceived?.Invoke(flushedPayload);
        }
    }

    private void ExpireStalledJoin()
    {
        if (!IsRunning || IsConnected)
        {
            return;
        }

        var timeout = TimeSpan.FromMilliseconds(_settings.DisconnectTimeoutMs);
        if (Stopwatch.GetElapsedTime(_joinStartedAt) > timeout)
        {
            EndSession(NetworkDisconnectReason.ConnectionFailed);
        }
    }
}
