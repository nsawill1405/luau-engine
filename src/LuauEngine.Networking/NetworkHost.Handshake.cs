using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using LiteNetLib;

namespace LuauEngine.Networking;

public sealed partial class NetworkHost
{
    private void HandleConnectionRequest(ConnectionRequest request)
    {
        if (!request.Data.TryGetString(out var connectionKey) ||
            !request.Data.TryGetInt(out var protocolVersion))
        {
            request.Reject(new[] { (byte)NetworkDisconnectReasonByte.Rejected });
            return;
        }

        if (connectionKey != ConnectionKey)
        {
            request.Reject(new[] { (byte)NetworkDisconnectReasonByte.Rejected });
            return;
        }

        if (protocolVersion != ProtocolVersion)
        {
            request.Reject(new[] { (byte)NetworkDisconnectReasonByte.ProtocolMismatch });
            return;
        }

        if (_settings.JoinCode is not { } joinCode)
        {
            AcceptPlaintextRequest(request);
            return;
        }

        AcceptEncryptedRequest(request, joinCode);
    }

    private void AcceptEncryptedRequest(ConnectionRequest request, JoinCode joinCode)
    {
        // the key must end the data exactly; the membership only arrives sealed inside ClientFinished
        if (!request.Data.TryGetBytesWithLength(out var clientPublicKey) || request.Data.AvailableBytes != 0)
        {
            request.Reject(new[] { (byte)NetworkDisconnectReasonByte.Rejected });
            return;
        }

        using var hostKeyPair = SessionHandshake.CreateKeyPair();
        var hostPublicKey = SessionHandshake.ExportPublicKey(hostKeyPair);
        if (!SessionHandshake.TryDeriveKeys(
                hostKeyPair,
                clientPublicKey,
                joinCode,
                clientPublicKey,
                hostPublicKey,
                out var keys))
        {
            request.Reject(new[] { (byte)NetworkDisconnectReasonByte.Rejected });
            return;
        }

        var peer = request.Accept();
        _pendingHandshakes[peer.Id] = new HostHandshake(peer, clientPublicKey, hostPublicKey, keys);
    }

    private void HandleTransportConnected(NetPeer peer)
    {
        if (!IsEncrypted)
        {
            _peers[peer.Id] = peer;
            PeerConnected?.Invoke(peer.Id);
            return;
        }

        if (!TryGetPendingHandshake(peer, out var handshake))
        {
            return;
        }

        var confirmTag = SessionHandshake.ComputeServerConfirmTag(
            handshake.Keys,
            handshake.ClientPublicKey,
            handshake.HostPublicKey);
        var serverHello = SecureFrames.WriteServerHello(handshake.HostPublicKey, confirmTag);
        peer.Send(serverHello, DeliveryMethod.ReliableOrdered);
    }

    private void HandleTransportDisconnected(NetPeer peer, DisconnectInfo disconnectInfo)
    {
        var reason = NetworkDisconnectMapper.Map(disconnectInfo);
        if (TryGetPendingHandshake(peer, out _))
        {
            _pendingHandshakes.Remove(peer.Id);
            HandshakeFailed?.Invoke(reason);
            return;
        }

        // peers closed locally after a failed check are already gone and reported
        var isTracked = _peers.TryGetValue(peer.Id, out var trackedPeer) && ReferenceEquals(trackedPeer, peer);
        if (!isTracked)
        {
            return;
        }

        _peers.Remove(peer.Id);
        _members.Remove(peer.Id);
        RemoveCipher(peer.Id);
        PeerDisconnected?.Invoke(peer.Id, reason);
    }

    private void HandleTransportReceive(
        NetPeer peer,
        NetPacketReader reader,
        byte channel,
        DeliveryMethod deliveryMethod)
    {
        if (!IsEncrypted)
        {
            var payload = reader.GetBytesWithLength();
            reader.Recycle();
            if (payload != null)
            {
                MessageReceived?.Invoke(peer.Id, payload);
            }

            return;
        }

        var frame = reader.GetRemainingBytes();
        reader.Recycle();
        if (TryGetPendingHandshake(peer, out var handshake))
        {
            HandlePendingFrame(handshake, frame);
            return;
        }

        if (_ciphers.TryGetValue(peer.Id, out var cipher))
        {
            HandleDataFrame(peer, cipher, frame, deliveryMethod);
        }
    }

    private void HandlePendingFrame(HostHandshake handshake, byte[] frame)
    {
        // sequenced data can overtake ClientFinished on its own channel so it is dropped not punished
        if (SecureFrames.IsDataFrame(frame))
        {
            return;
        }

        var expectedTag = SessionHandshake.ComputeClientConfirmTag(
            handshake.Keys,
            handshake.ClientPublicKey,
            handshake.HostPublicKey);
        if (!SecureFrames.TryReadClientFinished(frame, out var confirmTag, out var sealedMembership) ||
            !SessionHandshake.TagsMatch(expectedTag, confirmTag))
        {
            CloseUnauthenticatedPeer(handshake.Peer);
            return;
        }

        var cipher = SessionCipher.ForHost(handshake.Keys);
        var openResult = cipher.Open(sealedMembership, SessionDeliveryKind.ReliableOrdered, out var membership);
        if (openResult != SessionOpenResult.Accepted ||
            !MemberTokens.TryDecodeMembership(membership, out var memberToken, out var migrationPort))
        {
            cipher.Dispose();
            CloseUnauthenticatedPeer(handshake.Peer);
            return;
        }

        // membership only counts once the confirm tag and the sealed block both check out
        var peerId = handshake.Peer.Id;
        _pendingHandshakes.Remove(peerId);
        _ciphers[peerId] = cipher;
        _peers[peerId] = handshake.Peer;
        RecordMember(handshake.Peer, memberToken, migrationPort);
        PeerConnected?.Invoke(peerId);
    }

    private void HandleDataFrame(NetPeer peer, SessionCipher cipher, byte[] frame, DeliveryMethod deliveryMethod)
    {
        var deliveryKind = SecureFrames.ToDeliveryKind(deliveryMethod);
        if (deliveryKind == null || !SecureFrames.IsDataFrame(frame))
        {
            CloseUnauthenticatedPeer(peer);
            return;
        }

        var sealedPayload = frame.AsSpan(SecureFrames.HeaderBytes);
        var result = cipher.Open(sealedPayload, deliveryKind.Value, out var payload);
        if (result == SessionOpenResult.Replayed)
        {
            return;
        }

        if (result == SessionOpenResult.AuthenticationFailed)
        {
            CloseUnauthenticatedPeer(peer);
            return;
        }

        MessageReceived?.Invoke(peer.Id, payload);
    }

    private void CloseUnauthenticatedPeer(NetPeer peer)
    {
        var wasPending = _pendingHandshakes.Remove(peer.Id);
        var wasConnected = _peers.Remove(peer.Id);
        RemoveCipher(peer.Id);
        _manager?.DisconnectPeer(peer, new[] { (byte)NetworkDisconnectReasonByte.AuthenticationFailed });
        if (wasPending)
        {
            HandshakeFailed?.Invoke(NetworkDisconnectReason.AuthenticationFailed);
        }

        if (wasConnected)
        {
            PeerDisconnected?.Invoke(peer.Id, NetworkDisconnectReason.AuthenticationFailed);
        }
    }

    private void ExpireStalledHandshakes()
    {
        if (_pendingHandshakes.Count == 0)
        {
            return;
        }

        var timeout = TimeSpan.FromMilliseconds(_settings.DisconnectTimeoutMs);
        var stalledHandshakes = _pendingHandshakes.Values
            .Where(handshake => Stopwatch.GetElapsedTime(handshake.StartedAt) > timeout)
            .ToList();
        foreach (var handshake in stalledHandshakes)
        {
            CloseUnauthenticatedPeer(handshake.Peer);
        }
    }

    private bool TryGetPendingHandshake(NetPeer peer, [NotNullWhen(true)] out HostHandshake? handshake)
    {
        if (_pendingHandshakes.TryGetValue(peer.Id, out handshake) && ReferenceEquals(handshake.Peer, peer))
        {
            return true;
        }

        handshake = null;
        return false;
    }

    private void RemoveCipher(int peerId)
    {
        if (_ciphers.Remove(peerId, out var cipher))
        {
            cipher.Dispose();
        }
    }
}
