using System.Text;

namespace LuauEngine.Networking;

// reliable shared-state replication: the host broadcasts changed keys and sends a full copy
// to late joiners. the caps are enforced on write so a buggy host fails loudly instead of
// flooding the wire.
public static class SharedStateMessages
{
    public const byte MessageType = 5;
    public const int MaxKeys = 256;
    public const int MaxStringBytes = 1024;

    public static byte[] Write(IReadOnlyDictionary<string, SharedStateValue> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count > MaxKeys)
        {
            throw new InvalidOperationException(
                "Shared state messages carry at most " + MaxKeys + " keys, got " + entries.Count + ".");
        }

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(MessageType);
        writer.Write(TransformReplicationMessages.ProtocolVersion);
        writer.Write(entries.Count);
        IOrderedEnumerable<KeyValuePair<string, SharedStateValue>> sorted =
            entries.OrderBy(pair => pair.Key, StringComparer.Ordinal);
        foreach (KeyValuePair<string, SharedStateValue> entry in sorted)
        {
            ValidateEntry(entry.Key, entry.Value);
            writer.Write(entry.Key);
            writer.Write((byte)entry.Value.Kind);
            switch (entry.Value.Kind)
            {
                case SharedStateValueKind.Number:
                    writer.Write(entry.Value.Number);
                    break;
                case SharedStateValueKind.String:
                    writer.Write(entry.Value.Text ?? string.Empty);
                    break;
                case SharedStateValueKind.Boolean:
                    writer.Write(entry.Value.Flag);
                    break;
            }
        }

        return stream.ToArray();
    }

    public static IReadOnlyDictionary<string, SharedStateValue> Read(byte[] payload)
    {
        return ReplicationWire.ReadMessage(payload, MessageType, reader =>
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > MaxKeys)
            {
                throw new NetworkReplicationException("Shared state key count " + count + " is out of range.");
            }

            Dictionary<string, SharedStateValue> entries = new(StringComparer.Ordinal);
            for (int index = 0; index < count; index++)
            {
                string key = reader.ReadString();
                byte kindByte = reader.ReadByte();
                if (!Enum.IsDefined((SharedStateValueKind)kindByte))
                {
                    throw new NetworkReplicationException("Unknown shared state value kind " + kindByte + ".");
                }

                SharedStateValue value = (SharedStateValueKind)kindByte switch
                {
                    SharedStateValueKind.Number => SharedStateValue.FromNumber(reader.ReadDouble()),
                    SharedStateValueKind.String => ReadStringValue(reader),
                    SharedStateValueKind.Boolean => SharedStateValue.FromBoolean(reader.ReadBoolean()),
                    _ => SharedStateValue.RemovedEntry,
                };
                if (value.Kind == SharedStateValueKind.Number && !double.IsFinite(value.Number))
                {
                    throw new NetworkReplicationException("Shared state numbers must be finite.");
                }

                entries[key] = value;
            }

            return (IReadOnlyDictionary<string, SharedStateValue>)entries;
        });
    }

    private static SharedStateValue ReadStringValue(BinaryReader reader)
    {
        string text = reader.ReadString();
        if (Encoding.UTF8.GetByteCount(text) > MaxStringBytes)
        {
            throw new NetworkReplicationException("Shared state string exceeds " + MaxStringBytes + " bytes.");
        }

        return SharedStateValue.FromString(text);
    }

    private static void ValidateEntry(string key, SharedStateValue value)
    {
        if (string.IsNullOrEmpty(key))
        {
            throw new InvalidOperationException("Shared state keys must be non-empty.");
        }

        if (value.Kind == SharedStateValueKind.Number && !double.IsFinite(value.Number))
        {
            throw new InvalidOperationException("Shared state numbers must be finite, key '" + key + "'.");
        }

        if (value.Kind == SharedStateValueKind.String &&
            Encoding.UTF8.GetByteCount(value.Text ?? string.Empty) > MaxStringBytes)
        {
            throw new InvalidOperationException(
                "Shared state string for key '" + key + "' exceeds " + MaxStringBytes + " bytes.");
        }
    }
}
