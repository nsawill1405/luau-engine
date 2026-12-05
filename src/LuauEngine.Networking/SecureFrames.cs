using LiteNetLib;
using LiteNetLib.Utils;

namespace LuauEngine.Networking;

internal static class SecureFrames
{
    public const byte ServerHelloType = 1;
    public const byte ClientFinishedType = 2;
    public const byte DataType = 3;
    public const int HeaderBytes = 1;
    public const int DataOverheadBytes = HeaderBytes + SessionCipher.OverheadBytes;

    public static NetDataWriter WriteServerHello(byte[] hostPublicKey, byte[] confirmTag)
    {
        var writer = new NetDataWriter();
        writer.Put(ServerHelloType);
        writer.Put(hostPublicKey);
        writer.Put(confirmTag);
        return writer;
    }

    public static bool TryReadServerHello(byte[] frame, out byte[] hostPublicKey, out byte[] confirmTag)
    {
        var expectedLength = HeaderBytes + SessionHandshake.PublicKeyBytes + SessionHandshake.ConfirmTagBytes;
        hostPublicKey = Array.Empty<byte>();
        confirmTag = Array.Empty<byte>();
        if (frame.Length != expectedLength || frame[0] != ServerHelloType)
        {
            return false;
        }

        var tagStart = HeaderBytes + SessionHandshake.PublicKeyBytes;
        hostPublicKey = frame[HeaderBytes..tagStart];
        confirmTag = frame[tagStart..];
        return true;
    }

    // the membership rides sealed with the first reliable counter so the token never crosses the wire in clear
    public static NetDataWriter WriteClientFinished(byte[] confirmTag, byte[] sealedMembership)
    {
        var writer = new NetDataWriter();
        writer.Put(ClientFinishedType);
        writer.Put(confirmTag);
        writer.Put(sealedMembership);
        return writer;
    }

    public static bool TryReadClientFinished(byte[] frame, out byte[] confirmTag, out byte[] sealedMembership)
    {
        var tagEnd = HeaderBytes + SessionHandshake.ConfirmTagBytes;
        var expectedLength = tagEnd + SessionCipher.OverheadBytes + MemberTokens.MembershipBytes;
        confirmTag = Array.Empty<byte>();
        sealedMembership = Array.Empty<byte>();
        if (frame.Length != expectedLength || frame[0] != ClientFinishedType)
        {
            return false;
        }

        confirmTag = frame[HeaderBytes..tagEnd];
        sealedMembership = frame[tagEnd..];
        return true;
    }

    public static bool IsDataFrame(byte[] frame)
    {
        return frame.Length >= HeaderBytes && frame[0] == DataType;
    }

    public static byte[] CreateDataFrame(byte[] sealedPayload)
    {
        var frame = new byte[HeaderBytes + sealedPayload.Length];
        frame[0] = DataType;
        sealedPayload.CopyTo(frame, HeaderBytes);
        return frame;
    }

    public static byte[] CreatePlaintextFrame(byte[] payload)
    {
        var writer = new NetDataWriter();
        writer.PutBytesWithLength(payload);
        return writer.CopyData();
    }

    public static DeliveryMethod ToDeliveryMethod(SessionDeliveryKind deliveryKind)
    {
        return deliveryKind == SessionDeliveryKind.Sequenced
            ? DeliveryMethod.Sequenced
            : DeliveryMethod.ReliableOrdered;
    }

    public static SessionDeliveryKind? ToDeliveryKind(DeliveryMethod deliveryMethod)
    {
        return deliveryMethod switch
        {
            DeliveryMethod.ReliableOrdered => SessionDeliveryKind.ReliableOrdered,
            DeliveryMethod.Sequenced => SessionDeliveryKind.Sequenced,
            _ => null
        };
    }
}
