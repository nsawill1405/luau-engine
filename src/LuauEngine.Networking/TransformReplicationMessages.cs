namespace LuauEngine.Networking;

public static class TransformReplicationMessages
{
    public const byte EntityManifestType = 1;
    public const byte SnapshotType = 2;
    public const byte WelcomeType = 3;
    public const byte InputCommandType = 4;
    public const byte ProtocolVersion = 10;

    public static byte[] WriteWelcome(int peerId)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(WelcomeType);
        writer.Write(ProtocolVersion);
        writer.Write(peerId);
        return stream.ToArray();
    }

    public static int ReadWelcome(byte[] payload)
    {
        return ReplicationWire.ReadMessage(payload, WelcomeType, reader => reader.ReadInt32());
    }

    public static byte[] WriteInputCommand(ClientInputCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var movement = InputMovement.Clamp(command.Movement);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(InputCommandType);
        writer.Write(ProtocolVersion);
        writer.Write(command.Sequence);
        ReplicationWire.WriteVector(writer, movement);
        writer.Write(command.Buttons);
        return stream.ToArray();
    }

    public static ClientInputCommand ReadInputCommand(byte[] payload)
    {
        return ReplicationWire.ReadMessage(payload, InputCommandType, reader =>
        {
            var sequence = reader.ReadUInt32();
            var movement = ReplicationWire.ReadVector(reader);
            if (!InputMovement.IsFinite(movement))
            {
                throw new NetworkReplicationException("Input command movement must be finite.");
            }

            var buttons = reader.ReadUInt32();
            if (!NetworkButtons.IsValid(buttons))
            {
                throw new NetworkReplicationException("Input command carries unknown button bits.");
            }

            return new ClientInputCommand(sequence, InputMovement.Clamp(movement)) { Buttons = buttons };
        });
    }
}
