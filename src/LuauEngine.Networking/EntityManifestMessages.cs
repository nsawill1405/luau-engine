using System.Text;
using LuauEngine.Scene;

namespace LuauEngine.Networking;

public static class EntityManifestMessages
{
    public const int MaxSpawnKeyBytes = 64;

    public static byte[] WriteEntityManifest(NetworkEntityManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(TransformReplicationMessages.EntityManifestType);
        writer.Write(TransformReplicationMessages.ProtocolVersion);
        writer.Write(manifest.SceneBindings.Count);
        foreach (var binding in manifest.SceneBindings)
        {
            writer.Write(binding.NetworkId);
            writer.Write(binding.SceneObjectId.Value.ToByteArray());
            ReplicationWire.WriteOwner(writer, binding.OwnerPeerId);
        }

        writer.Write(manifest.SpawnedEntities.Count);
        foreach (var entry in manifest.SpawnedEntities)
        {
            writer.Write(entry.NetworkId);
            WriteSpawnKey(writer, entry.SpawnKey);
            ReplicationWire.WriteOwner(writer, entry.OwnerPeerId);
            ReplicationWire.WriteVector(writer, entry.Position);
            ReplicationWire.WriteVector(writer, entry.RotationDegrees);
            ReplicationWire.WriteVector(writer, entry.Scale);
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
        return ReplicationWire.ReadMessage(payload, TransformReplicationMessages.EntityManifestType, reader =>
        {
            var sceneBindings = ReadSceneBindings(reader);
            var spawnedEntities = ReadSpawnedEntities(reader);
            var destroyedSceneObjects = ReadDestroyedSceneObjects(reader);
            return new NetworkEntityManifest(sceneBindings, spawnedEntities, destroyedSceneObjects);
        });
    }

    private static List<NetworkEntityBinding> ReadSceneBindings(BinaryReader reader)
    {
        var count = ReplicationWire.ReadCount(reader);
        var bindings = new List<NetworkEntityBinding>();
        for (var index = 0; index < count; index++)
        {
            bindings.Add(new NetworkEntityBinding(
                reader.ReadUInt32(),
                new SceneObjectId(ReplicationWire.ReadGuid(reader)),
                ReplicationWire.ReadOwner(reader)));
        }

        return bindings;
    }

    private static List<NetworkSpawnEntry> ReadSpawnedEntities(BinaryReader reader)
    {
        var count = ReplicationWire.ReadCount(reader);
        var entries = new List<NetworkSpawnEntry>();
        for (var index = 0; index < count; index++)
        {
            entries.Add(new NetworkSpawnEntry(
                reader.ReadUInt32(),
                ReadSpawnKey(reader),
                ReplicationWire.ReadOwner(reader),
                ReplicationWire.ReadVector(reader),
                ReplicationWire.ReadVector(reader),
                ReplicationWire.ReadVector(reader)));
        }

        return entries;
    }

    private static List<SceneObjectId> ReadDestroyedSceneObjects(BinaryReader reader)
    {
        var count = ReplicationWire.ReadCount(reader);
        var destroyedSceneObjects = new List<SceneObjectId>();
        for (var index = 0; index < count; index++)
        {
            destroyedSceneObjects.Add(new SceneObjectId(ReplicationWire.ReadGuid(reader)));
        }

        return destroyedSceneObjects;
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
}
