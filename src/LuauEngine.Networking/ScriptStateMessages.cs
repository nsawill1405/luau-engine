using System.Numerics;

namespace LuauEngine.Networking;

// reliable replication of declared script instance fields. instance keys pair an entity key
// (the entity's network id when it has one, else its scene object id) with the script asset id,
// so values survive migration even though entities are renumbered across worlds. entity-reference
// fields travel as the referenced entity's key and decode to nil when the target has no key.
public static class ScriptStateMessages
{
    public const byte MessageType = 8;
    public const int MaxInstancesPerMessage = 512;
    public const int MaxFieldsPerInstance = 64;
    public const int MaxStringBytes = 1024;

    public static byte[] Write(IReadOnlyList<ScriptInstanceStateUpdate> instances)
    {
        ArgumentNullException.ThrowIfNull(instances);
        if (instances.Count > MaxInstancesPerMessage)
        {
            throw new InvalidOperationException(
                "Script state messages carry at most " + MaxInstancesPerMessage + " instances.");
        }

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(MessageType);
        writer.Write(TransformReplicationMessages.ProtocolVersion);
        writer.Write(instances.Count);
        foreach (ScriptInstanceStateUpdate instance in instances)
        {
            if (instance.Fields.Count > MaxFieldsPerInstance)
            {
                throw new InvalidOperationException(
                    "Script state instances carry at most " + MaxFieldsPerInstance + " fields.");
            }

            WriteEntityKey(writer, instance.Key.EntityKey);
            writer.Write(instance.Key.ScriptAssetId);
            writer.Write(instance.Fields.Count);
            IOrderedEnumerable<KeyValuePair<string, ScriptStateValue>> sortedFields =
                instance.Fields.OrderBy(pair => pair.Key, StringComparer.Ordinal);
            foreach (KeyValuePair<string, ScriptStateValue> field in sortedFields)
            {
                writer.Write(field.Key);
                ScriptStateValue value = field.Value;
                writer.Write((byte)value.Kind);
                switch (value.Kind)
                {
                    case ScriptStateValueKind.Number:
                        writer.Write(value.Number);
                        break;
                    case ScriptStateValueKind.String:
                        ValidateString(value.Text ?? string.Empty);
                        writer.Write(value.Text ?? string.Empty);
                        break;
                    case ScriptStateValueKind.Boolean:
                        writer.Write(value.Flag);
                        break;
                    case ScriptStateValueKind.Vector:
                        writer.Write(value.Vector.X);
                        writer.Write(value.Vector.Y);
                        writer.Write(value.Vector.Z);
                        break;
                    case ScriptStateValueKind.EntityReference:
                        WriteEntityKey(writer, value.Target!);
                        break;
                }
            }
        }

        return stream.ToArray();
    }

    public static IReadOnlyList<ScriptInstanceStateUpdate> Read(byte[] payload)
    {
        return ReplicationWire.ReadMessage(payload, MessageType, reader =>
        {
            int instanceCount = ReplicationWire.ReadCount(reader);
            if (instanceCount > MaxInstancesPerMessage)
            {
                throw new NetworkReplicationException("Script state instance count is out of range.");
            }

            List<ScriptInstanceStateUpdate> instances = new();
            for (int index = 0; index < instanceCount; index++)
            {
                ScriptEntityKey entityKey = ReadEntityKey(reader);
                string assetId = reader.ReadString();
                int fieldCount = ReplicationWire.ReadCount(reader);
                if (fieldCount > MaxFieldsPerInstance)
                {
                    throw new NetworkReplicationException("Script state field count is out of range.");
                }

                Dictionary<string, ScriptStateValue> fields = new(StringComparer.Ordinal);
                for (int fieldIndex = 0; fieldIndex < fieldCount; fieldIndex++)
                {
                    string name = reader.ReadString();
                    var kind = (ScriptStateValueKind)reader.ReadByte();
                    ScriptStateValue value = kind switch
                    {
                        ScriptStateValueKind.Nil => ScriptStateValue.Nil,
                        ScriptStateValueKind.Number => ScriptStateValue.ForNumber(reader.ReadDouble()),
                        ScriptStateValueKind.String => ScriptStateValue.ForString(reader.ReadString()),
                        ScriptStateValueKind.Boolean => ScriptStateValue.ForBoolean(reader.ReadBoolean()),
                        ScriptStateValueKind.Vector => ScriptStateValue.ForVector(
                            new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle())),
                        ScriptStateValueKind.EntityReference =>
                            ScriptStateValue.ForEntityReference(ReadEntityKey(reader)),
                        _ => throw new NetworkReplicationException(
                            "Unknown script state value kind " + (byte)kind + "."),
                    };
                    fields[name] = value;
                }

                instances.Add(new ScriptInstanceStateUpdate(new ScriptInstanceStateKey(entityKey, assetId), fields));
            }

            return instances;
        });
    }

    private static void WriteEntityKey(BinaryWriter writer, ScriptEntityKey key)
    {
        writer.Write((byte)key.Kind);
        switch (key.Kind)
        {
            case ScriptEntityKeyKind.NetworkId:
                writer.Write(key.NetworkId);
                break;
            case ScriptEntityKeyKind.SceneObject:
                writer.Write(key.SceneObjectId.ToByteArray());
                break;
        }
    }

    private static ScriptEntityKey ReadEntityKey(BinaryReader reader)
    {
        var kind = (ScriptEntityKeyKind)reader.ReadByte();
        return kind switch
        {
            ScriptEntityKeyKind.NetworkId => ScriptEntityKey.ForNetworkId(reader.ReadUInt32()),
            ScriptEntityKeyKind.SceneObject => ScriptEntityKey.ForSceneObject(new Guid(reader.ReadBytes(16))),
            _ => throw new NetworkReplicationException("Unknown script entity key kind " + (byte)kind + "."),
        };
    }

    private static void ValidateString(string value)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(value) > MaxStringBytes)
        {
            throw new InvalidOperationException("Script state strings are capped at 1 KB.");
        }
    }
}

public enum ScriptEntityKeyKind
{
    NetworkId = 1,
    SceneObject = 2,
}

// stable identity of an entity across worlds: network id when the entity is replicated,
// scene object id otherwise (both survive migration; raw entity ids do not)
public sealed record ScriptEntityKey
{
    private ScriptEntityKey(ScriptEntityKeyKind kind, uint networkId, Guid sceneObjectId)
    {
        Kind = kind;
        NetworkId = networkId;
        SceneObjectId = sceneObjectId;
    }

    public ScriptEntityKeyKind Kind { get; }

    public uint NetworkId { get; }

    public Guid SceneObjectId { get; }

    public static ScriptEntityKey ForNetworkId(uint networkId)
    {
        return new ScriptEntityKey(ScriptEntityKeyKind.NetworkId, networkId, Guid.Empty);
    }

    public static ScriptEntityKey ForSceneObject(Guid sceneObjectId)
    {
        return new ScriptEntityKey(ScriptEntityKeyKind.SceneObject, 0, sceneObjectId);
    }
}

public sealed record ScriptInstanceStateKey(ScriptEntityKey EntityKey, string ScriptAssetId);

public sealed record ScriptInstanceStateUpdate(
    ScriptInstanceStateKey Key,
    IReadOnlyDictionary<string, ScriptStateValue> Fields);

public enum ScriptStateValueKind
{
    Nil = 0,
    Number = 1,
    String = 2,
    Boolean = 3,
    Vector = 4,
    EntityReference = 5,
}

public sealed record ScriptStateValue
{
    private ScriptStateValue(
        ScriptStateValueKind kind, double number, string? text, bool flag, Vector3 vector, ScriptEntityKey? target)
    {
        Kind = kind;
        Number = number;
        Text = text;
        Flag = flag;
        Vector = vector;
        Target = target;
    }

    public ScriptStateValueKind Kind { get; }

    public double Number { get; }

    public string? Text { get; }

    public bool Flag { get; }

    public Vector3 Vector { get; }

    public ScriptEntityKey? Target { get; }

    public static ScriptStateValue Nil { get; } = new(ScriptStateValueKind.Nil, 0.0, null, false, default, null);

    public static ScriptStateValue ForNumber(double number)
    {
        return new ScriptStateValue(ScriptStateValueKind.Number, number, null, false, default, null);
    }

    public static ScriptStateValue ForString(string text)
    {
        return new ScriptStateValue(ScriptStateValueKind.String, 0.0, text, false, default, null);
    }

    public static ScriptStateValue ForBoolean(bool flag)
    {
        return new ScriptStateValue(ScriptStateValueKind.Boolean, 0.0, null, flag, default, null);
    }

    public static ScriptStateValue ForVector(Vector3 vector)
    {
        return new ScriptStateValue(ScriptStateValueKind.Vector, 0.0, null, false, vector, null);
    }

    public static ScriptStateValue ForEntityReference(ScriptEntityKey target)
    {
        return new ScriptStateValue(ScriptStateValueKind.EntityReference, 0.0, null, false, default, target);
    }
}
