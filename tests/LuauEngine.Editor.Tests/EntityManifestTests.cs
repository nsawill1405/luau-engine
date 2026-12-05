using System.Text;
using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class EntityManifestTests
{
    [Fact]
    public void EntityManifestRoundTripsBindingsSpawnsAndDestroyedObjects()
    {
        var ownedSceneObject = SceneObjectId.New();
        var unownedSceneObject = SceneObjectId.New();
        var destroyedSceneObject = SceneObjectId.New();
        var sceneBindings = new[]
        {
            new NetworkEntityBinding(7, ownedSceneObject, 3),
            new NetworkEntityBinding(8, unownedSceneObject, null)
        };
        var spawnedEntities = new[]
        {
            new NetworkSpawnEntry(
                9,
                "ownedAvatar",
                3,
                new Vector3(1.0, 2.0, 3.0),
                new Vector3(10.0, 20.0, 30.0),
                new Vector3(2.0, 3.0, 4.0)),
            new NetworkSpawnEntry(
                10,
                "unownedAvatar",
                null,
                new Vector3(4.0, 5.0, 6.0),
                Vector3.Zero,
                Vector3.One)
        };
        var manifest = new NetworkEntityManifest(
            sceneBindings,
            spawnedEntities,
            new[] { destroyedSceneObject });

        var payload = TransformReplicationMessages.WriteEntityManifest(manifest);
        var roundTripped = TransformReplicationMessages.ReadEntityManifest(payload);

        Assert.Equal(2, roundTripped.SceneBindings.Count);
        Assert.Equal(3, roundTripped.SceneBindings[0].OwnerPeerId);
        Assert.Null(roundTripped.SceneBindings[1].OwnerPeerId);
        Assert.Equal(2, roundTripped.SpawnedEntities.Count);
        var spawned = roundTripped.SpawnedEntities[0];
        Assert.Equal((uint)9, spawned.NetworkId);
        Assert.Equal("ownedAvatar", spawned.SpawnKey);
        Assert.Equal(3, spawned.OwnerPeerId);
        Assert.Equal(3.0, spawned.Position.Z, precision: 5);
        Assert.Equal(20.0, spawned.RotationDegrees.Y, precision: 5);
        Assert.Equal(4.0, spawned.Scale.Z, precision: 5);
        Assert.Null(roundTripped.SpawnedEntities[1].OwnerPeerId);
        Assert.Equal(destroyedSceneObject, Assert.Single(roundTripped.DestroyedSceneObjects));
    }

    [Fact]
    public void EntityManifestReaderRejectsTruncatedPayloads()
    {
        var truncatedPayload = new byte[]
        {
            TransformReplicationMessages.EntityManifestType,
            TransformReplicationMessages.ProtocolVersion,
            1
        };

        Assert.Throws<NetworkReplicationException>(
            () => TransformReplicationMessages.ReadEntityManifest(truncatedPayload));
    }

    [Fact]
    public void EntityManifestWriterRejectsOverLengthSpawnKeys()
    {
        var spawnKey = new string('a', TransformReplicationMessages.MaxSpawnKeyBytes + 1);
        var manifest = new NetworkEntityManifest(
            Array.Empty<NetworkEntityBinding>(),
            new[]
            {
                new NetworkSpawnEntry(1, spawnKey, null, Vector3.Zero, Vector3.Zero, Vector3.One)
            },
            Array.Empty<SceneObjectId>());

        Assert.Throws<ArgumentException>(() => TransformReplicationMessages.WriteEntityManifest(manifest));
    }

    [Fact]
    public void EntityManifestReaderRejectsOverLengthSpawnKeys()
    {
        var payload = WriteManifestWithRawSpawnKeyLength(
            TransformReplicationMessages.MaxSpawnKeyBytes + 1);

        Assert.Throws<NetworkReplicationException>(
            () => TransformReplicationMessages.ReadEntityManifest(payload));
    }

    private static byte[] WriteManifestWithRawSpawnKeyLength(int spawnKeyLength)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(TransformReplicationMessages.EntityManifestType);
        writer.Write(TransformReplicationMessages.ProtocolVersion);
        writer.Write(0);
        writer.Write(1);
        writer.Write((uint)1);
        writer.Write((ushort)spawnKeyLength);
        writer.Write(Encoding.UTF8.GetBytes(new string('a', spawnKeyLength)));
        return stream.ToArray();
    }
}
