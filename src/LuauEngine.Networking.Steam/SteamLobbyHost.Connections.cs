using System.Diagnostics;

namespace LuauEngine.Networking.Steam;

public sealed partial class SteamLobbyHost
{
    private void HandleConnectionStatusChanged(SteamConnectionStatus status)
    {
        if (!IsRunning || _backend == null)
        {
            return;
        }

        if (_connections.TryGetValue(status.Connection, out var peer))
        {
            var isClosed = status.State is SteamConnectionState.ClosedByPeer or SteamConnectionState.ProblemDetected;
            if (isClosed)
            {
                // whatever the peer sent before closing still counts
                ReceiveMessages(peer);
                DropConnection(peer, SteamEndReasons.FromStatus(status, wasConnected: true));
            }

            return;
        }

        var isIncoming = status.ListenSocket == _listenSocket && status.State == SteamConnectionState.Connecting;
        if (isIncoming)
        {
            HandleIncomingConnection(status);
        }
    }

    private void HandleIncomingConnection(SteamConnectionStatus status)
    {
        var backend = _backend!;

        // the lobby is the guest list: anyone outside it is turned away before a peer exists
        var isLobbyMember = LobbyId != 0 && backend.GetLobbyMembers(LobbyId).Contains(status.RemoteSteamId);
        if (!isLobbyMember || !backend.AcceptConnection(status.Connection))
        {
            backend.CloseConnection(status.Connection, SteamEndReasons.Rejected, linger: false);
            return;
        }

        var link = new SteamPeerConnection(status.Connection, status.RemoteSteamId);
        _connections[status.Connection] = new SteamHostPeer(link);
    }

    private void ReceiveMessages()
    {
        foreach (var peer in _connections.Values.ToList())
        {
            ReceiveMessages(peer);
        }
    }

    private void ReceiveMessages(SteamHostPeer peer)
    {
        var frames = _backend!.ReceiveMessages(peer.Link.Connection);
        foreach (var frame in frames)
        {
            // a frame can close the connection, and later frames from it no longer count
            if (!_connections.ContainsKey(peer.Link.Connection))
            {
                return;
            }

            HandleFrame(peer, frame);
        }
    }

    private void HandleFrame(SteamHostPeer peer, byte[] frame)
    {
        if (frame.Length == 0)
        {
            return;
        }

        if (!peer.IsReady)
        {
            HandleHello(peer, frame);
            return;
        }

        if (frame[0] == SteamFrames.ReliableType)
        {
            MessageReceived?.Invoke(peer.PeerId, frame[SteamFrames.TypeBytes..]);
            return;
        }

        if (SteamFrames.TryReadCounterFrame(frame, SteamFrames.SequencedType, out var sequence, out var payload))
        {
            if (peer.Link.TryAcceptSequence(sequence))
            {
                MessageReceived?.Invoke(peer.PeerId, payload);
            }

            return;
        }

        if (SteamFrames.TryReadCounterFrame(frame, SteamFrames.FlushAckType, out var flushId, out _) &&
            flushId == _lastFlushId)
        {
            _unflushedPeerIds?.Remove(peer.PeerId);
        }
    }

    private void HandleHello(SteamHostPeer peer, byte[] frame)
    {
        if (!SteamFrames.TryReadHello(frame, out var protocolVersion, out var memberToken, out var canBecomeHost))
        {
            CloseConnection(peer, SteamEndReasons.Rejected);
            return;
        }

        if (protocolVersion != _protocolVersion)
        {
            CloseConnection(peer, SteamEndReasons.ProtocolMismatch);
            return;
        }

        peer.PeerId = _nextPeerId++;
        peer.MemberToken = memberToken;
        peer.CanBecomeHost = canBecomeHost;
        _peers[peer.PeerId] = peer;
        SendFrame(peer, SteamFrames.WriteAccepted(), reliable: true);
        PeerConnected?.Invoke(peer.PeerId);
    }

    private void ExpireStalledHandshakes()
    {
        var timeout = TimeSpan.FromMilliseconds(_options.HandshakeTimeoutMs);
        var stalledPeers = _connections.Values
            .Where(peer => !peer.IsReady && Stopwatch.GetElapsedTime(peer.Link.OpenedAt) > timeout)
            .ToList();
        foreach (var peer in stalledPeers)
        {
            CloseConnection(peer, SteamEndReasons.Rejected);
        }
    }

    private void RaiseKickedDisconnects()
    {
        var kickedPeerIds = _kickedPeerIds.ToList();
        _kickedPeerIds.Clear();
        foreach (var peerId in kickedPeerIds)
        {
            PeerDisconnected?.Invoke(peerId, NetworkDisconnectReason.LocalStop);
        }
    }

    private void DropConnection(SteamHostPeer peer, NetworkDisconnectReason reason)
    {
        CloseConnection(peer, SteamEndReasons.LocalStop);
        if (peer.IsReady && _peers.Remove(peer.PeerId))
        {
            PeerDisconnected?.Invoke(peer.PeerId, reason);
        }
    }

    private void CloseConnection(SteamHostPeer peer, int endReason)
    {
        _connections.Remove(peer.Link.Connection);
        _backend?.CloseConnection(peer.Link.Connection, endReason, linger: true);
    }
}
