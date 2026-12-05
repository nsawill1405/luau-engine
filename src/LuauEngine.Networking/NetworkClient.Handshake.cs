using System.Diagnostics;
using System.Security.Cryptography;
using LiteNetLib;
using LiteNetLib.Utils;

namespace LuauEngine.Networking;

public sealed partial class NetworkClient
{
    private ECDiffieHellman? _keyPair;
    private byte[] _clientPublicKey = Array.Empty<byte>();
    private SessionCipher? _cipher;
    private long _transportConnectedAt;

    // lets tests inspect the exact bytes of each connection request
    internal Action<byte[]>? ConnectionRequestObserver { get; set; }

    private NetDataWriter CreateConnectionData()
    {
        var connectionData = new NetDataWriter();
        connectionData.Put(_connectionKey);
        connectionData.Put(_protocolVersion);
        if (IsEncrypted)
        {
            // a fresh key pair per attempt keeps every session's keys independent
            _keyPair?.Dispose();
            _keyPair = SessionHandshake.CreateKeyPair();
            _clientPublicKey = SessionHandshake.ExportPublicKey(_keyPair);
            connectionData.PutBytesWithLength(_clientPublicKey);
        }
        else
        {
            // plaintext sessions are dev only so the membership still rides in the request there
            MemberTokens.WriteMembership(connectionData, MemberToken, _settings.MigrationListenPort);
        }

        ConnectionRequestObserver?.Invoke(connectionData.CopyData());
        return connectionData;
    }

    private void HandleTransportConnected(NetPeer peer)
    {
        _serverPeer = peer;
        if (!IsEncrypted)
        {
            MarkConnected();
            return;
        }

        // the session only counts as connected once ServerHello proves the host knows the join code
        _transportConnectedAt = Stopwatch.GetTimestamp();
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
                MessageReceived?.Invoke(payload);
            }

            return;
        }

        var frame = reader.GetRemainingBytes();
        reader.Recycle();
        if (!IsRunning)
        {
            return;
        }

        if (_cipher == null)
        {
            HandleServerHello(frame);
            return;
        }

        HandleDataFrame(frame, deliveryMethod);
    }

    private void HandleServerHello(byte[] frame)
    {
        if (_keyPair == null || _settings.JoinCode is not { } joinCode)
        {
            return;
        }

        if (!SecureFrames.TryReadServerHello(frame, out var hostPublicKey, out var confirmTag))
        {
            FailAuthentication();
            return;
        }

        if (!SessionHandshake.TryDeriveKeys(
                _keyPair,
                hostPublicKey,
                joinCode,
                _clientPublicKey,
                hostPublicKey,
                out var keys))
        {
            FailAuthentication();
            return;
        }

        var expectedTag = SessionHandshake.ComputeServerConfirmTag(keys, _clientPublicKey, hostPublicKey);
        if (!SessionHandshake.TagsMatch(expectedTag, confirmTag))
        {
            FailAuthentication();
            return;
        }

        var finishedTag = SessionHandshake.ComputeClientConfirmTag(keys, _clientPublicKey, hostPublicKey);
        _cipher = SessionCipher.ForClient(keys);
        var membership = MemberTokens.EncodeMembership(MemberToken, _settings.MigrationListenPort);
        var sealedMembership = _cipher.Seal(membership, SessionDeliveryKind.ReliableOrdered);
        var clientFinished = SecureFrames.WriteClientFinished(finishedTag, sealedMembership);
        _serverPeer?.Send(clientFinished, DeliveryMethod.ReliableOrdered);
        _keyPair.Dispose();
        _keyPair = null;
        MarkConnected();
    }

    private void HandleDataFrame(byte[] frame, DeliveryMethod deliveryMethod)
    {
        if (_cipher == null)
        {
            return;
        }

        var deliveryKind = SecureFrames.ToDeliveryKind(deliveryMethod);
        if (deliveryKind == null || !SecureFrames.IsDataFrame(frame))
        {
            FailAuthentication();
            return;
        }

        var sealedPayload = frame.AsSpan(SecureFrames.HeaderBytes);
        var result = _cipher.Open(sealedPayload, deliveryKind.Value, out var payload);
        if (result == SessionOpenResult.Replayed)
        {
            return;
        }

        if (result == SessionOpenResult.AuthenticationFailed)
        {
            FailAuthentication();
            return;
        }

        MessageReceived?.Invoke(payload);
    }

    private void FailAuthentication()
    {
        // tell the host why before the socket goes away so both sides agree on the reason
        if (_serverPeer != null && _manager != null)
        {
            _manager.DisconnectPeer(_serverPeer, new[] { (byte)NetworkDisconnectReasonByte.AuthenticationFailed });
        }

        EndSession(NetworkDisconnectReason.AuthenticationFailed);
    }

    private void ExpireStalledHandshake()
    {
        var awaitingServerHello = IsEncrypted && _serverPeer != null && _cipher == null && _transportConnectedAt != 0;
        if (!awaitingServerHello)
        {
            return;
        }

        var timeout = TimeSpan.FromMilliseconds(_settings.DisconnectTimeoutMs);
        if (Stopwatch.GetElapsedTime(_transportConnectedAt) > timeout)
        {
            FailAuthentication();
        }
    }

    private void ClearHandshake()
    {
        _keyPair?.Dispose();
        _keyPair = null;
        _clientPublicKey = Array.Empty<byte>();
        _cipher?.Dispose();
        _cipher = null;
        _transportConnectedAt = 0;
    }
}
