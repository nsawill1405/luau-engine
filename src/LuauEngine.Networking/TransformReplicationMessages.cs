using System.Text;
using LuauEngine.Scene;

namespace LuauEngine.Networking;

public static class TransformReplicationMessages
{
    public const byte EntityManifestType = 1;
    public const byte SnapshotType = 2;
    public const byte WelcomeType = 3;
    public const byte InputCommandType = 4;
    public const byte ProtocolVersion = 3;
    public const int MaxSpawnKeyBytes = 64;

    public static byte[] WriteEntityManifest(NetworkEntityManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(EntityManifestType);
        writer.Write(ProtocolVersion);
        writer.Write(manifest.SceneBindings.Count);
        foreach (var binding in manifest.SceneBindings)
        {
            writer.Write(binding.NetworkId);
            writer.Write(binding.SceneObjectId.Value.ToByteArray());
            WriteOwner(writer, binding.OwnerPeerId);
        }

        writer.Write(manifest.SpawnedEntities.Count);
        foreach (var entry in manifest.SpawnedEntities)
        {
            writer.Write(entry.NetworkId);
            WriteSpawnKey(writer, entry.SpawnKey);
            WriteOwner(writer, entry.OwnerPeerId);
            WriteVector(writer, entry.Position);
            WriteVector(writer, entry.RotationDegrees);
            WriteVector(writer, entry.Scale);
        }

        writer.Write(manifest.DestroyedSceneObjects.Count);
        foreach (var sceneObjectId in manifest.DestroyedSceneObjects)
        {
            writer.Write(sceneObjectId.Value.ToByteArray());
        }

        return stream.ToArray();
    }

    public static NetworkEntityManifest ReadEntityManifest(byte[] payload)
    {
        return ReadMessage(payload, EntityManifestType, reader =>
        {
            var sceneBindings = ReadSceneBindings(reader);
            var spawnedEntities = ReadSpawnedEntities(reader);
            var destroyedSceneObjects = ReadDestroyedSceneObjects(reader);
            return new NetworkEntityManifest(sceneBindings, spawnedEntities, destroyedSceneObjects);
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

    private static List<NetworkEntityBinding> ReadSceneBindings(BinaryReader reader)
    {
        var count = ReadCount(reader);
        var bindings = new List<NetworkEntityBinding>();
        for (var index = 0; index < count; index++)
        {
            bindings.Add(new NetworkEntityBinding(
                reader.ReadUInt32(),
                new SceneObjectId(ReadGuid(reader)),
                ReadOwner(reader)));
        }

        return bindings;
    }

    private static List<NetworkSpawnEntry> ReadSpawnedEntities(BinaryReader reader)
    {
        var count = ReadCount(reader);
        var entries = new List<NetworkSpawnEntry>();
        for (var index = 0; index < count; index++)
        {
            entries.Add(new NetworkSpawnEntry(
                reader.ReadUInt32(),
                ReadSpawnKey(reader),
                ReadOwner(reader),
                ReadVector(reader),
                ReadVector(reader),
                ReadVector(reader)));
        }

        return entries;
    }

    private static List<SceneObjectId> ReadDestroyedSceneObjects(BinaryReader reader)
    {
        var count = ReadCount(reader);
        var destroyedSceneObjects = new List<SceneObjectId>();
        for (var index = 0; index < count; index++)
        {
            destroyedSceneObjects.Add(new SceneObjectId(ReadGuid(reader)));
        }

        return destroyedSceneObjects;
    }

    private static void WriteOwner(BinaryWriter writer, int? ownerPeerId)
    {
        writer.Write(ownerPeerId.HasValue);
        if (ownerPeerId.HasValue)
        {
            writer.Write(ownerPeerId.Value);
        }
    }

    private static int? ReadOwner(BinaryReader reader)
    {
        var hasOwner = reader.ReadBoolean();
        return hasOwner ? reader.ReadInt32() : null;
    }

    private static void WriteSpawnKey(BinaryWriter writer, string spawnKey)
    {
        ArgumentNullException.ThrowIfNull(spawnKey);
        var bytes = Encoding.UTF8.GetBytes(spawnKey);
        if (bytes.Length > MaxSpawnKeyBytes)
        {
            throw new ArgumentException($"Spawn key cannot exceed {MaxSpawnKeyBytes} UTF-8 bytes.", nameof(spawnKey));
        }

        writer.Write((ushort)bytes.Length);
        writer.Write(bytes);
    }

    private static string ReadSpawnKey(BinaryReader reader)
    {
        var byteCount = reader.ReadUInt16();
        if (byteCount > MaxSpawnKeyBytes)
        {
            throw new NetworkReplicationException($"Spawn key cannot exceed {MaxSpawnKeyBytes} UTF-8 bytes.");
        }

        var bytes = reader.ReadBytes(byteCount);
        if (bytes.Length != byteCount)
        {
            throw new NetworkReplicationException("Replication message payload is truncated.");
        }

        return Encoding.UTF8.GetString(bytes);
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
