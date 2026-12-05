using System.Buffers.Binary;
using System.Security.Cryptography;

namespace LuauEngine.Networking;

internal enum SessionDirection : byte
{
    ClientToHost = 1,
    HostToClient = 2
}

internal enum SessionDeliveryKind : byte
{
    ReliableOrdered = 0,
    Sequenced = 1
}

internal enum SessionOpenResult
{
    Accepted,
    Replayed,
    AuthenticationFailed
}

internal sealed class SessionCipher : IDisposable
{
    public const int CounterBytes = 8;
    public const int TagBytes = 16;
    public const int OverheadBytes = CounterBytes + TagBytes;

    private const int NonceBytes = 12;
    private const int DeliveryKindCount = 2;

    private readonly AesGcm _sendCipher;
    private readonly AesGcm _receiveCipher;
    private readonly SessionDirection _sendDirection;
    private readonly SessionDirection _receiveDirection;
    private readonly ulong[] _lastSentCounters = new ulong[DeliveryKindCount];
    private readonly ulong[] _lastAcceptedCounters = new ulong[DeliveryKindCount];

    private SessionCipher(
        byte[] sendKey,
        SessionDirection sendDirection,
        byte[] receiveKey,
        SessionDirection receiveDirection)
    {
        _sendCipher = new AesGcm(sendKey, TagBytes);
        _receiveCipher = new AesGcm(receiveKey, TagBytes);
        _sendDirection = sendDirection;
        _receiveDirection = receiveDirection;
    }

    public static SessionCipher ForClient(SessionKeys keys)
    {
        return new SessionCipher(
            keys.ClientToHost,
            SessionDirection.ClientToHost,
            keys.HostToClient,
            SessionDirection.HostToClient);
    }

    public static SessionCipher ForHost(SessionKeys keys)
    {
        return new SessionCipher(
            keys.HostToClient,
            SessionDirection.HostToClient,
            keys.ClientToHost,
            SessionDirection.ClientToHost);
    }

    public byte[] Seal(ReadOnlySpan<byte> payload, SessionDeliveryKind kind)
    {
        var kindIndex = (int)kind;
        if (_lastSentCounters[kindIndex] == ulong.MaxValue)
        {
            throw new InvalidOperationException("The session counter is exhausted.");
        }

        var counter = _lastSentCounters[kindIndex] + 1;
        _lastSentCounters[kindIndex] = counter;
        var sealedPayload = new byte[OverheadBytes + payload.Length];
        var counterSpan = sealedPayload.AsSpan(0, CounterBytes);
        var cipherSpan = sealedPayload.AsSpan(CounterBytes, payload.Length);
        var tagSpan = sealedPayload.AsSpan(CounterBytes + payload.Length, TagBytes);
        BinaryPrimitives.WriteUInt64LittleEndian(counterSpan, counter);
        var nonce = CreateNonce(_sendDirection, kind, counter);
        _sendCipher.Encrypt(nonce, payload, cipherSpan, tagSpan);
        return sealedPayload;
    }

    public SessionOpenResult Open(ReadOnlySpan<byte> sealedPayload, SessionDeliveryKind kind, out byte[] payload)
    {
        payload = Array.Empty<byte>();
        if (sealedPayload.Length < OverheadBytes)
        {
            return SessionOpenResult.AuthenticationFailed;
        }

        var kindIndex = (int)kind;
        var counter = BinaryPrimitives.ReadUInt64LittleEndian(sealedPayload[..CounterBytes]);
        if (counter <= _lastAcceptedCounters[kindIndex])
        {
            return SessionOpenResult.Replayed;
        }

        var cipherLength = sealedPayload.Length - OverheadBytes;
        var cipherSpan = sealedPayload.Slice(CounterBytes, cipherLength);
        var tagSpan = sealedPayload.Slice(CounterBytes + cipherLength, TagBytes);
        var nonce = CreateNonce(_receiveDirection, kind, counter);
        var plaintext = new byte[cipherLength];
        try
        {
            _receiveCipher.Decrypt(nonce, cipherSpan, tagSpan, plaintext);
        }
        catch (AuthenticationTagMismatchException)
        {
            return SessionOpenResult.AuthenticationFailed;
        }

        // only move the window forward once the packet proved it is genuine
        _lastAcceptedCounters[kindIndex] = counter;
        payload = plaintext;
        return SessionOpenResult.Accepted;
    }

    public void Dispose()
    {
        _sendCipher.Dispose();
        _receiveCipher.Dispose();
    }

    private static byte[] CreateNonce(SessionDirection direction, SessionDeliveryKind kind, ulong counter)
    {
        var nonce = new byte[NonceBytes];
        nonce[0] = (byte)direction;
        nonce[1] = (byte)kind;
        BinaryPrimitives.WriteUInt64LittleEndian(nonce.AsSpan(4), counter);
        return nonce;
    }
}
