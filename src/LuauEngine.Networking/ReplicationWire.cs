using LuauEngine.Scene;

namespace LuauEngine.Networking;

internal static class ReplicationWire
{
    internal static T ReadMessage<T>(byte[] payload, byte expectedType, Func<BinaryReader, T> readPayload)
    {
        try
        {
            using var reader = OpenMessage(payload, expectedType);
            return readPayload(reader);
        }
        catch (EndOfStreamException exception)
        {
            throw new NetworkReplicationException("Replication message payload is truncated.", exception);
        }
    }

    internal static BinaryReader OpenMessage(byte[] payload, byte expectedType)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (payload.Length < 2 ||
            payload[0] != expectedType ||
            payload[1] != TransformReplicationMessages.ProtocolVersion)
        {
            throw new NetworkReplicationException("Replication message type or version is invalid.");
        }

        var reader = new BinaryReader(new MemoryStream(payload));
        reader.ReadByte();
        reader.ReadByte();
        return reader;
    }

    internal static int ReadCount(BinaryReader reader)
    {
        var count = reader.ReadInt32();
        if (count < 0)
        {
            throw new NetworkReplicationException("Replication message count is invalid.");
        }

        return count;
    }

    internal static Guid ReadGuid(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(16);
        if (bytes.Length != 16)
        {
            throw new NetworkReplicationException("Replication message payload is truncated.");
        }

        return new Guid(bytes);
    }

    internal static void WriteVector(BinaryWriter writer, Vector3 value)
    {
        writer.Write((float)value.X);
        writer.Write((float)value.Y);
        writer.Write((float)value.Z);
    }

    internal static Vector3 ReadVector(BinaryReader reader)
    {
        return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }

    internal static void WriteOwner(BinaryWriter writer, int? ownerPeerId)
    {
        writer.Write(ownerPeerId.HasValue);
        if (ownerPeerId.HasValue)
        {
            writer.Write(ownerPeerId.Value);
        }
    }

    internal static int? ReadOwner(BinaryReader reader)
    {
        var hasOwner = reader.ReadBoolean();
        return hasOwner ? reader.ReadInt32() : null;
    }
}
