using LuauEngine.Scene;

namespace LuauEngine.Networking;

// owner-authoritative replication wire: clients stream the state of the entities they own to the
// host every fixed step, and the host answers with a correction whenever it had to clamp one
public static class OwnerStateMessages
{
    public const byte OwnerStateType = 6;
    public const byte OwnerCorrectionType = 7;

    public static byte[] WriteOwnerState(
        uint networkId,
        uint clientTick,
        Vector3 position,
        Vector3 rotationDegrees,
        Vector3 linearVelocity)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(OwnerStateType);
        writer.Write(TransformReplicationMessages.ProtocolVersion);
        writer.Write(networkId);
        writer.Write(clientTick);
        ReplicationWire.WriteVector(writer, position);
        ReplicationWire.WriteVector(writer, rotationDegrees);
        ReplicationWire.WriteVector(writer, linearVelocity);
        return stream.ToArray();
    }

    public static OwnerState ReadOwnerState(byte[] payload)
    {
        return ReplicationWire.ReadMessage(payload, OwnerStateType, reader =>
        {
            uint networkId = reader.ReadUInt32();
            uint clientTick = reader.ReadUInt32();
            Vector3 position = ReplicationWire.ReadVector(reader);
            Vector3 rotationDegrees = ReplicationWire.ReadVector(reader);
            Vector3 linearVelocity = ReplicationWire.ReadVector(reader);
            return new OwnerState(networkId, clientTick, position, rotationDegrees, linearVelocity);
        });
    }

    public static byte[] WriteOwnerCorrection(
        uint networkId,
        Vector3 position,
        Vector3 rotationDegrees,
        Vector3 linearVelocity)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(OwnerCorrectionType);
        writer.Write(TransformReplicationMessages.ProtocolVersion);
        writer.Write(networkId);
        ReplicationWire.WriteVector(writer, position);
        ReplicationWire.WriteVector(writer, rotationDegrees);
        ReplicationWire.WriteVector(writer, linearVelocity);
        return stream.ToArray();
    }

    public static OwnerCorrection ReadOwnerCorrection(byte[] payload)
    {
        return ReplicationWire.ReadMessage(payload, OwnerCorrectionType, reader =>
        {
            uint networkId = reader.ReadUInt32();
            Vector3 position = ReplicationWire.ReadVector(reader);
            Vector3 rotationDegrees = ReplicationWire.ReadVector(reader);
            Vector3 linearVelocity = ReplicationWire.ReadVector(reader);
            return new OwnerCorrection(networkId, position, rotationDegrees, linearVelocity);
        });
    }
}

public readonly record struct OwnerState(
    uint NetworkId,
    uint ClientTick,
    Vector3 Position,
    Vector3 RotationDegrees,
    Vector3 LinearVelocity);

public readonly record struct OwnerCorrection(
    uint NetworkId,
    Vector3 Position,
    Vector3 RotationDegrees,
    Vector3 LinearVelocity);
