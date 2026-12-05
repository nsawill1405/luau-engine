using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class InputCommandTests
{
    [Fact]
    public void ReplicationMessagesRoundTripOwnershipWelcomeAndInput()
    {
        var ownedObjectId = SceneObjectId.New();
        var unownedObjectId = SceneObjectId.New();
        var bindings = new[]
        {
            new NetworkEntityBinding(7, ownedObjectId, 13),
            new NetworkEntityBinding(8, unownedObjectId, null)
        };

        var manifest = new NetworkEntityManifest(
            bindings,
            Array.Empty<NetworkSpawnEntry>(),
            Array.Empty<SceneObjectId>());
        var bindingPayload = EntityManifestMessages.WriteEntityManifest(manifest);
        var roundTrippedBindings = EntityManifestMessages.ReadEntityManifest(bindingPayload).SceneBindings;

        Assert.Equal(2, roundTrippedBindings.Count);
        Assert.Equal(13, roundTrippedBindings[0].OwnerPeerId);
        Assert.Null(roundTrippedBindings[1].OwnerPeerId);
        Assert.Equal(ownedObjectId, roundTrippedBindings[0].SceneObjectId);

        var welcomePayload = TransformReplicationMessages.WriteWelcome(4);
        Assert.Equal(4, TransformReplicationMessages.ReadWelcome(welcomePayload));

        var command = new ClientInputCommand(9, new Vector3(0.25, 0.5, 0.75));
        var commandPayload = TransformReplicationMessages.WriteInputCommand(command);
        var roundTrippedCommand = TransformReplicationMessages.ReadInputCommand(commandPayload);
        Assert.Equal((uint)9, roundTrippedCommand.Sequence);
        Assert.Equal(0.25, roundTrippedCommand.Movement.X, precision: 5);
        Assert.Equal(0.5, roundTrippedCommand.Movement.Y, precision: 5);
        Assert.Equal(0.75, roundTrippedCommand.Movement.Z, precision: 5);
    }

    [Fact]
    public void InputCommandReaderClampsMovementToUnitLength()
    {
        var command = new ClientInputCommand(1, new Vector3(3.0, 4.0, 0.0));
        var payload = TransformReplicationMessages.WriteInputCommand(command);

        var roundTripped = TransformReplicationMessages.ReadInputCommand(payload);

        Assert.Equal(0.6, roundTripped.Movement.X, precision: 5);
        Assert.Equal(0.8, roundTripped.Movement.Y, precision: 5);
        var magnitudeSquared = roundTripped.Movement.X * roundTripped.Movement.X +
            roundTripped.Movement.Y * roundTripped.Movement.Y +
            roundTripped.Movement.Z * roundTripped.Movement.Z;
        Assert.Equal(1.0, magnitudeSquared, precision: 5);

        var largeCommand = new ClientInputCommand(2, new Vector3(1.0e200, 0.0, 0.0));
        var largePayload = TransformReplicationMessages.WriteInputCommand(largeCommand);
        var roundTrippedLarge = TransformReplicationMessages.ReadInputCommand(largePayload);
        Assert.Equal(1.0, roundTrippedLarge.Movement.X, precision: 5);
    }

    [Fact]
    public void InputCommandReaderRejectsNonFiniteMovement()
    {
        var nanPayload = WriteRawInputCommand(float.NaN, 0.0f, 0.0f);
        var infinityPayload = WriteRawInputCommand(float.PositiveInfinity, 0.0f, 0.0f);

        Assert.Throws<NetworkReplicationException>(
            () => TransformReplicationMessages.ReadInputCommand(nanPayload));
        Assert.Throws<NetworkReplicationException>(
            () => TransformReplicationMessages.ReadInputCommand(infinityPayload));
    }

    [Fact]
    public void InputCommandReaderRejectsTruncatedPayloads()
    {
        var truncatedPayload = new byte[]
        {
            TransformReplicationMessages.InputCommandType,
            TransformReplicationMessages.ProtocolVersion,
            1
        };

        Assert.Throws<NetworkReplicationException>(
            () => TransformReplicationMessages.ReadInputCommand(truncatedPayload));
    }

    [Fact]
    public void InputCommandQueueRejectsDuplicateAndOlderSequences()
    {
        var queue = new InputCommandQueue();

        Assert.True(queue.TryEnqueue(1, new ClientInputCommand(2, Vector3.Zero)));
        Assert.False(queue.TryEnqueue(1, new ClientInputCommand(2, Vector3.Zero)));
        Assert.False(queue.TryEnqueue(1, new ClientInputCommand(1, Vector3.Zero)));
        Assert.True(queue.TryEnqueue(1, new ClientInputCommand(3, Vector3.Zero)));
    }

    [Fact]
    public void InputCommandQueueDequeuesInSequenceOrder()
    {
        var queue = new InputCommandQueue();
        queue.TryEnqueue(1, new ClientInputCommand(1, Vector3.Zero));
        queue.TryEnqueue(1, new ClientInputCommand(2, Vector3.Zero));

        Assert.True(queue.TryDequeue(1, out var first));
        Assert.True(queue.TryDequeue(1, out var second));

        Assert.Equal((uint)1, first.Sequence);
        Assert.Equal((uint)2, second.Sequence);
        Assert.False(queue.TryDequeue(1, out _));
    }

    [Fact]
    public void InputCommandQueueDropsOldestCommandsWhenFull()
    {
        var queue = new InputCommandQueue();
        for (uint sequence = 1; sequence <= 9; sequence++)
        {
            Assert.True(queue.TryEnqueue(1, new ClientInputCommand(sequence, Vector3.Zero)));
        }

        Assert.Equal(1, queue.DroppedInputCount);
        for (uint sequence = 2; sequence <= 9; sequence++)
        {
            Assert.True(queue.TryDequeue(1, out var command));
            Assert.Equal(sequence, command.Sequence);
        }

        Assert.False(queue.TryDequeue(1, out _));
    }

    [Fact]
    public void InputCommandQueueRemovePeerResetsSequenceTracking()
    {
        var queue = new InputCommandQueue();
        queue.TryEnqueue(1, new ClientInputCommand(1, Vector3.Zero));

        queue.RemovePeer(1);

        Assert.True(queue.TryEnqueue(1, new ClientInputCommand(1, Vector3.Zero)));
    }

    private static byte[] WriteRawInputCommand(float x, float y, float z)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(TransformReplicationMessages.InputCommandType);
        writer.Write(TransformReplicationMessages.ProtocolVersion);
        writer.Write((uint)1);
        writer.Write(x);
        writer.Write(y);
        writer.Write(z);
        return stream.ToArray();
    }
}
