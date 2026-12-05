using System.Buffers.Binary;

namespace LuauEngine.Networking.Steam;

// every Steam message starts with one type byte; sequenced and flush frames add a little-endian counter
internal static class SteamFrames
{
    public const byte HelloType = 1;
    public const byte AcceptedType = 2;
    public const byte ReliableType = 3;
    public const byte SequencedType = 4;
    public const byte FlushType = 5;
    public const byte FlushAckType = 6;
    public const int TypeBytes = 1;
    public const int CounterBytes = sizeof(uint);
    public const int SequencedHeaderBytes = TypeBytes + CounterBytes;

    // one SDR datagram, so a lost fragment never takes a whole snapshot packet with it
    public const int MaxUnreliableMessageBytes = 1200;

    // Steam's own limit for a single message, k_cbMaxSteamNetworkingSocketsMessageSizeSend
    public const int MaxReliableMessageBytes = 512 * 1024;

    private const int TokenBytes = 16;
    private const int HelloBytes = TypeBytes + sizeof(int) + TokenBytes + 1;

    public static byte[] WriteHello(int protocolVersion, Guid memberToken, bool canBecomeHost)
    {
        var frame = new byte[HelloBytes];
        frame[0] = HelloType;
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(TypeBytes), protocolVersion);
        memberToken.TryWriteBytes(frame.AsSpan(TypeBytes + sizeof(int), TokenBytes));
        frame[^1] = canBecomeHost ? (byte)1 : (byte)0;
        return frame;
    }

    public static bool TryReadHello(byte[] frame, out int protocolVersion, out Guid memberToken, out bool canBecomeHost)
    {
        protocolVersion = 0;
        memberToken = Guid.Empty;
        canBecomeHost = false;
        if (frame.Length != HelloBytes || frame[0] != HelloType || frame[^1] > 1)
        {
            return false;
        }

        protocolVersion = BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(TypeBytes));
        memberToken = new Guid(frame.AsSpan(TypeBytes + sizeof(int), TokenBytes));
        canBecomeHost = frame[^1] == 1;
        return true;
    }

    public static byte[] WriteAccepted()
    {
        return new[] { AcceptedType };
    }

    public static byte[] WriteReliable(byte[] payload)
    {
        return Prefix(ReliableType, payload);
    }

    public static byte[] WriteSequenced(uint sequence, byte[] payload)
    {
        return PrefixWithCounter(SequencedType, sequence, payload);
    }

    public static byte[] WriteFlush(uint flushId, byte[] payload)
    {
        return PrefixWithCounter(FlushType, flushId, payload);
    }

    public static byte[] WriteFlushAck(uint flushId)
    {
        return PrefixWithCounter(FlushAckType, flushId, Array.Empty<byte>());
    }

    public static bool TryReadCounterFrame(byte[] frame, byte frameType, out uint counter, out byte[] payload)
    {
        counter = 0;
        payload = Array.Empty<byte>();
        if (frame.Length < SequencedHeaderBytes || frame[0] != frameType)
        {
            return false;
        }

        counter = BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(TypeBytes));
        payload = frame[SequencedHeaderBytes..];
        return true;
    }

    private static byte[] Prefix(byte frameType, byte[] payload)
    {
        var frame = new byte[TypeBytes + payload.Length];
        frame[0] = frameType;
        payload.CopyTo(frame, TypeBytes);
        return frame;
    }

    private static byte[] PrefixWithCounter(byte frameType, uint counter, byte[] payload)
    {
        var frame = new byte[SequencedHeaderBytes + payload.Length];
        frame[0] = frameType;
        BinaryPrimitives.WriteUInt32LittleEndian(frame.AsSpan(TypeBytes), counter);
        payload.CopyTo(frame, SequencedHeaderBytes);
        return frame;
    }
}
