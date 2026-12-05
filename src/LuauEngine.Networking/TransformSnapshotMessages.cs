namespace LuauEngine.Networking;

public static class TransformSnapshotMessages
{
    private const int SnapshotHeaderBytes = 14;
    private const int SnapshotEntryBytes = 40;

    public static byte[] WriteSnapshot(
        uint tick,
        uint lastProcessedInputSequence,
        IReadOnlyCollection<TransformSnapshotEntry> entries)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(TransformReplicationMessages.SnapshotType);
        writer.Write(TransformReplicationMessages.ProtocolVersion);
        writer.Write(tick);
        writer.Write(lastProcessedInputSequence);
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

    public static TransformSnapshot ReadSnapshot(byte[] payload)
    {
        return ReplicationWire.ReadMessage(payload, TransformReplicationMessages.SnapshotType, reader =>
        {
            var tick = reader.ReadUInt32();
            var lastProcessedInputSequence = reader.ReadUInt32();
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

            return new TransformSnapshot(tick, lastProcessedInputSequence, entries);
        });
    }

    public static IReadOnlyList<byte[]> WriteSnapshotPackets(
        uint tick,
        uint lastProcessedInputSequence,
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
            return new[] { WriteSnapshot(tick, lastProcessedInputSequence, entries) };
        }

        var packets = new List<byte[]>();
        var packetEntries = new List<TransformSnapshotEntry>();
        var packetBytes = SnapshotHeaderBytes;
        foreach (var entry in entries)
        {
            if (packetEntries.Count > 0 && packetBytes + SnapshotEntryBytes > maxPayloadBytes)
            {
                packets.Add(WriteSnapshot(tick, lastProcessedInputSequence, packetEntries));
                packetEntries.Clear();
                packetBytes = SnapshotHeaderBytes;
            }

            packetEntries.Add(entry);
            packetBytes += SnapshotEntryBytes;
        }

        packets.Add(WriteSnapshot(tick, lastProcessedInputSequence, packetEntries));
        return packets;
    }
}
