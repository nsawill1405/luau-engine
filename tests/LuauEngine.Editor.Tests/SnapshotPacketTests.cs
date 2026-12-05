using LuauEngine.Networking;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SnapshotPacketTests
{
    [Fact]
    public void WriteSnapshotPacketsSplitsWithinMaximumPayloadSize()
    {
        var entries = new List<TransformSnapshotEntry>();
        for (uint networkId = 1; networkId <= 5; networkId++)
        {
            entries.Add(CreateEntry(networkId));
        }

        var packets = TransformSnapshotMessages.WriteSnapshotPackets(42, 7, entries, 130);

        Assert.Equal(3, packets.Count);
        Assert.All(packets, packet => Assert.True(packet.Length <= 130));
        var roundTrippedEntries = new List<TransformSnapshotEntry>();
        foreach (var packet in packets)
        {
            var snapshot = TransformSnapshotMessages.ReadSnapshot(packet);
            Assert.Equal((uint)42, snapshot.Tick);
            Assert.Equal((uint)7, snapshot.LastProcessedInputSequence);
            var packetEntries = snapshot.Entries;
            roundTrippedEntries.AddRange(packetEntries);
        }

        Assert.Equal(entries, roundTrippedEntries);
    }

    [Fact]
    public void WriteSnapshotPacketsWritesOneHeaderPacketForZeroEntries()
    {
        var packets = TransformSnapshotMessages.WriteSnapshotPackets(
            42,
            3,
            new List<TransformSnapshotEntry>(),
            54);

        var packet = Assert.Single(packets);
        var snapshot = TransformSnapshotMessages.ReadSnapshot(packet);
        Assert.Equal((uint)42, snapshot.Tick);
        Assert.Equal((uint)3, snapshot.LastProcessedInputSequence);
        Assert.Empty(snapshot.Entries);
    }

    [Fact]
    public void WriteSnapshotPacketsRejectsPayloadTooSmallForOneEntry()
    {
        var entries = new List<TransformSnapshotEntry> { CreateEntry(1) };

        Assert.Throws<ArgumentOutOfRangeException>(
            () => TransformSnapshotMessages.WriteSnapshotPackets(42, 0, entries, 53));
    }


    [Fact]
    public void SnapshotReaderRejectsProtocolVersionThreePayload()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(TransformReplicationMessages.SnapshotType);
        writer.Write((byte)3);
        writer.Write((uint)42);
        writer.Write((uint)0);
        writer.Write(0);

        Assert.Throws<NetworkReplicationException>(
            () => TransformSnapshotMessages.ReadSnapshot(stream.ToArray()));
    }

    [Fact]
    public void SnapshotPacketSplittingUsesFourteenByteHeader()
    {
        var entries = new List<TransformSnapshotEntry> { CreateEntry(1) };

        var packets = TransformSnapshotMessages.WriteSnapshotPackets(42, 0, entries, 54);

        var packet = Assert.Single(packets);
        Assert.Equal(54, packet.Length);
    }

    private static TransformSnapshotEntry CreateEntry(uint networkId)
    {
        return new TransformSnapshotEntry(
            networkId,
            new Vector3(networkId, 0.0, 0.0),
            Vector3.Zero,
            Vector3.One);
    }
}
