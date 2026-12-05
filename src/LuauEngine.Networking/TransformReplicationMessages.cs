using LuauEngine.Scene;

namespace LuauEngine.Networking;

public static class TransformReplicationMessages
{
    public const byte SceneBindingType = 1;
    public const byte SnapshotType = 2;
    public const byte WelcomeType = 3;
    public const byte InputCommandType = 4;
    public const byte ProtocolVersion = 2;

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
            writer.Write(binding.OwnerPeerId.HasValue);
            if (binding.OwnerPeerId.HasValue)
            {
                writer.Write(binding.OwnerPeerId.Value);
            }
        }

        return stream.ToArray();
    }

    public static IReadOnlyList<NetworkEntityBinding> ReadSceneBinding(byte[] payload)
    {
        return ReadMessage(payload, SceneBindingType, reader =>
        {
            var count = ReadCount(reader);
            var bindings = new List<NetworkEntityBinding>();
            for (var index = 0; index < count; index++)
            {
                var networkId = reader.ReadUInt32();
                var sceneObjectId = new SceneObjectId(ReadGuid(reader));
                var hasOwner = reader.ReadBoolean();
                var ownerPeerId = hasOwner ? reader.ReadInt32() : (int?)null;
                bindings.Add(new NetworkEntityBinding(networkId, sceneObjectId, ownerPeerId));
            }

            return bindings;
        });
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
        return ReadMessage(payload, SnapshotType, reader =>
        {
            var tick = reader.ReadUInt32();
            var count = ReadCount(reader);
            var entries = new List<TransformSnapshotEntry>();
            for (var index = 0; index < count; index++)
            {
                entries.Add(new TransformSnapshotEntry(
                    reader.ReadUInt32(),
                    ReadVector(reader),
                    ReadVector(reader),
                    ReadVector(reader)));
            }

            return (tick, (IReadOnlyList<TransformSnapshotEntry>)entries);
        });
    }

    public static byte[] WriteWelcome(int peerId)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(WelcomeType);
        writer.Write(ProtocolVersion);
        writer.Write(peerId);
        return stream.ToArray();
    }

    public static int ReadWelcome(byte[] payload)
    {
        return ReadMessage(payload, WelcomeType, reader => reader.ReadInt32());
    }

    public static byte[] WriteInputCommand(ClientInputCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var movement = InputMovement.Clamp(command.Movement);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(InputCommandType);
        writer.Write(ProtocolVersion);
        writer.Write(command.Sequence);
        WriteVector(writer, movement);
        return stream.ToArray();
    }

    public static ClientInputCommand ReadInputCommand(byte[] payload)
    {
        return ReadMessage(payload, InputCommandType, reader =>
        {
            var sequence = reader.ReadUInt32();
            var movement = ReadVector(reader);
            if (!InputMovement.IsFinite(movement))
            {
                throw new NetworkReplicationException("Input command movement must be finite.");
            }

            return new ClientInputCommand(sequence, InputMovement.Clamp(movement));
        });
    }

    private static T ReadMessage<T>(byte[] payload, byte expectedType, Func<BinaryReader, T> readPayload)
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

    private static int ReadCount(BinaryReader reader)
    {
        var count = reader.ReadInt32();
        if (count < 0)
        {
            throw new NetworkReplicationException("Replication message count is invalid.");
        }

        return count;
    }

    private static Guid ReadGuid(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(16);
        if (bytes.Length != 16)
        {
            throw new NetworkReplicationException("Replication message payload is truncated.");
        }

        return new Guid(bytes);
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
