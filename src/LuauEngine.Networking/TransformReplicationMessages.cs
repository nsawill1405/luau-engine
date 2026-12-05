using LuauEngine.Scene;

namespace LuauEngine.Networking;

public static class TransformReplicationMessages
{
    public const byte SceneBindingType = 1;
    public const byte SnapshotType = 2;
    public const byte ProtocolVersion = 1;

    public static byte[] WriteSceneBinding(IReadOnlyCollection<NetworkEntityBinding> bindings)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(SceneBindingType);
        writer.Write(ProtocolVersion);
        writer.Write(bindings.Count);
        foreach (var binding in bindings)
        {
            writer.Write(binding.NetworkId);
            writer.Write(binding.SceneObjectId.Value.ToByteArray());
        }

        return stream.ToArray();
    }

    public static IReadOnlyList<NetworkEntityBinding> ReadSceneBinding(byte[] payload)
    {
        using var reader = OpenMessage(payload, SceneBindingType);
        var count = reader.ReadInt32();
        var bindings = new List<NetworkEntityBinding>();
        for (var index = 0; index < count; index++)
        {
            bindings.Add(new NetworkEntityBinding(
                reader.ReadUInt32(),
                new SceneObjectId(new Guid(reader.ReadBytes(16)))));
        }

        return bindings;
    }

    public static byte[] WriteSnapshot(uint tick, IReadOnlyCollection<TransformSnapshotEntry> entries)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(SnapshotType);
        writer.Write(ProtocolVersion);
        writer.Write(tick);
        writer.Write(entries.Count);
        foreach (var entry in entries)
        {
            writer.Write(entry.NetworkId);
            WriteVector(writer, entry.Position);
            WriteVector(writer, entry.RotationDegrees);
            WriteVector(writer, entry.Scale);
        }

        return stream.ToArray();
    }

    public static (uint Tick, IReadOnlyList<TransformSnapshotEntry> Entries) ReadSnapshot(byte[] payload)
    {
        using var reader = OpenMessage(payload, SnapshotType);
        var tick = reader.ReadUInt32();
        var count = reader.ReadInt32();
        var entries = new List<TransformSnapshotEntry>();
        for (var index = 0; index < count; index++)
        {
            entries.Add(new TransformSnapshotEntry(
                reader.ReadUInt32(),
                ReadVector(reader),
                ReadVector(reader),
                ReadVector(reader)));
        }

        return (tick, entries);
    }

    private static BinaryReader OpenMessage(byte[] payload, byte expectedType)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (payload.Length < 2 || payload[0] != expectedType || payload[1] != ProtocolVersion)
        {
            throw new NetworkReplicationException("Replication message type or version is invalid.");
        }

        var reader = new BinaryReader(new MemoryStream(payload));
        reader.ReadByte();
        reader.ReadByte();
        return reader;
    }

    private static void WriteVector(BinaryWriter writer, Vector3 value)
    {
        writer.Write((float)value.X);
        writer.Write((float)value.Y);
        writer.Write((float)value.Z);
    }

    private static Vector3 ReadVector(BinaryReader reader)
    {
        return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }
}
