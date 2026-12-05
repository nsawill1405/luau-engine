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

        var packets = TransformSnapshotMessages.WriteSnapshotPackets(42, entries, 90);

        Assert.Equal(3, packets.Count);
        Assert.All(packets, packet => Assert.True(packet.Length <= 90));
        var roundTrippedEntries = new List<TransformSnapshotEntry>();
        foreach (var packet in packets)
        {
            var (tick, packetEntries) = TransformSnapshotMessages.ReadSnapshot(packet);
            Assert.Equal((uint)42, tick);
            roundTrippedEntries.AddRange(packetEntries);
        }

        Assert.Equal(entries, roundTrippedEntries);
    }

    [Fact]
    public void WriteSnapshotPacketsWritesOneHeaderPacketForZeroEntries()
    {
        var packets = TransformSnapshotMessages.WriteSnapshotPackets(
            42,
            new List<TransformSnapshotEntry>(),
            50);

        var packet = Assert.Single(packets);
        var (tick, entries) = TransformSnapshotMessages.ReadSnapshot(packet);
        Assert.Equal((uint)42, tick);
        Assert.Empty(entries);
    }

    [Fact]
    public void WriteSnapshotPacketsRejectsPayloadTooSmallForOneEntry()
    {
        var entries = new List<TransformSnapshotEntry> { CreateEntry(1) };

        Assert.Throws<ArgumentOutOfRangeException>(
            () => TransformSnapshotMessages.WriteSnapshotPackets(42, entries, 49));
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
