namespace LuauEngine.Networking;

public static class TransformSnapshotMessages
{
    private const int SnapshotHeaderBytes = 10;
    private const int SnapshotEntryBytes = 40;

    public static byte[] WriteSnapshot(uint tick, IReadOnlyCollection<TransformSnapshotEntry> entries)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(TransformReplicationMessages.SnapshotType);
        writer.Write(TransformReplicationMessages.ProtocolVersion);
        writer.Write(tick);
        writer.Write(entries.Count);
        foreach (var entry in entries)
        {
            writer.Write(entry.NetworkId);
            ReplicationWire.WriteVector(writer, entry.Position);
            ReplicationWire.WriteVector(writer, entry.RotationDegrees);
            ReplicationWire.WriteVector(writer, entry.Scale);
        }

        return stream.ToArray();
    }

    public static (uint Tick, IReadOnlyList<TransformSnapshotEntry> Entries) ReadSnapshot(byte[] payload)
    {
        return ReplicationWire.ReadMessage(payload, TransformReplicationMessages.SnapshotType, reader =>
        {
            var tick = reader.ReadUInt32();
            var count = ReplicationWire.ReadCount(reader);
            var entries = new List<TransformSnapshotEntry>();
            for (var index = 0; index < count; index++)
            {
                entries.Add(new TransformSnapshotEntry(
                    reader.ReadUInt32(),
                    ReplicationWire.ReadVector(reader),
                    ReplicationWire.ReadVector(reader),
                    ReplicationWire.ReadVector(reader)));
            }

            return (tick, (IReadOnlyList<TransformSnapshotEntry>)entries);
        });
    }

    public static IReadOnlyList<byte[]> WriteSnapshotPackets(
        uint tick,
        IReadOnlyList<TransformSnapshotEntry> entries,
        int maxPayloadBytes)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (maxPayloadBytes < SnapshotHeaderBytes + SnapshotEntryBytes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxPayloadBytes),
                "Snapshot payload size must fit the header and one entry.");
        }

        if (entries.Count == 0)
        {
            return new[] { WriteSnapshot(tick, entries) };
        }

        var packets = new List<byte[]>();
        var packetEntries = new List<TransformSnapshotEntry>();
        var packetBytes = SnapshotHeaderBytes;
        foreach (var entry in entries)
        {
            if (packetEntries.Count > 0 && packetBytes + SnapshotEntryBytes > maxPayloadBytes)
            {
                packets.Add(WriteSnapshot(tick, packetEntries));
                packetEntries.Clear();
                packetBytes = SnapshotHeaderBytes;
            }

            packetEntries.Add(entry);
            packetBytes += SnapshotEntryBytes;
        }

        packets.Add(WriteSnapshot(tick, packetEntries));
        return packets;
    }
}
