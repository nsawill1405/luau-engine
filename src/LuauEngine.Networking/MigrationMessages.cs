using System.Text;

namespace LuauEngine.Networking;

public static class MigrationMessages
{
    public const byte MigrationPlanType = 20;
    public const byte HostLeavingType = 21;
    public const int MaxAddressBytes = 64;

    private const byte NoEndpointKind = 0;

    public static byte[] WriteMigrationPlan(MigrationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(MigrationPlanType);
        writer.Write(TransformReplicationMessages.ProtocolVersion);
        writer.Write(plan.SessionId.ToByteArray());
        writer.Write(plan.Generation);
        writer.Write(plan.NextNetworkId);
        writer.Write(plan.Members.Count);
        foreach (var member in plan.Members)
        {
            writer.Write(member.MemberToken.ToByteArray());
            writer.Write(member.PeerId);
            WriteEndpoint(writer, member.Endpoint);
        }

        return stream.ToArray();
    }

    public static MigrationPlan ReadMigrationPlan(byte[] payload)
    {
        return ReplicationWire.ReadMessage(payload, MigrationPlanType, reader =>
        {
            var sessionId = ReplicationWire.ReadGuid(reader);
            var generation = reader.ReadUInt32();
            var nextNetworkId = reader.ReadUInt32();
            var count = ReplicationWire.ReadCount(reader);
            var members = new List<MigrationMember>();
            for (var index = 0; index < count; index++)
            {
                var memberToken = ReplicationWire.ReadGuid(reader);
                var peerId = reader.ReadInt32();
                var endpoint = ReadEndpoint(reader);
                members.Add(new MigrationMember(memberToken, peerId, endpoint));
            }

            return new MigrationPlan(sessionId, generation, nextNetworkId, members);
        });
    }

    public static byte[] WriteHostLeaving()
    {
        return new[] { HostLeavingType, TransformReplicationMessages.ProtocolVersion };
    }

    public static void ReadHostLeaving(byte[] payload)
    {
        ReplicationWire.ReadMessage(payload, HostLeavingType, _ => true);
    }

    private static void WriteEndpoint(BinaryWriter writer, NetworkEndpoint? endpoint)
    {
        // kind zero means the member cannot take over as host
        if (endpoint == null)
        {
            writer.Write(NoEndpointKind);
            return;
        }

        writer.Write((byte)endpoint.Kind);
        if (endpoint.Kind == NetworkEndpointKind.Steam)
        {
            writer.Write(endpoint.SteamId);
            return;
        }

        WriteAddress(writer, endpoint.Host);
        writer.Write((ushort)endpoint.Port);
    }

    private static NetworkEndpoint? ReadEndpoint(BinaryReader reader)
    {
        var kind = reader.ReadByte();
        if (kind == NoEndpointKind)
        {
            return null;
        }

        if (kind == (byte)NetworkEndpointKind.Steam)
        {
            var steamId = reader.ReadUInt64();
            return steamId == 0 ? throw InvalidEndpoint() : NetworkEndpoint.Steam(steamId);
        }

        if (kind != (byte)NetworkEndpointKind.Direct && kind != (byte)NetworkEndpointKind.Introducer)
        {
            throw new NetworkReplicationException($"Unknown member endpoint kind {kind}.");
        }

        var host = ReadAddress(reader);
        var port = reader.ReadUInt16();
        if (port == 0 || string.IsNullOrWhiteSpace(host))
        {
            throw InvalidEndpoint();
        }

        return kind == (byte)NetworkEndpointKind.Direct
            ? NetworkEndpoint.Direct(host, port)
            : NetworkEndpoint.Introducer(host, port);
    }

    private static NetworkReplicationException InvalidEndpoint()
    {
        return new NetworkReplicationException("Member endpoint is incomplete.");
    }

    private static void WriteAddress(BinaryWriter writer, string address)
    {
        var bytes = Encoding.UTF8.GetBytes(address);
        if (bytes.Length > MaxAddressBytes)
        {
            throw new ArgumentException(
                $"Member address cannot exceed {MaxAddressBytes} UTF-8 bytes.",
                nameof(address));
        }

        writer.Write((byte)bytes.Length);
        writer.Write(bytes);
    }

    private static string ReadAddress(BinaryReader reader)
    {
        var byteCount = reader.ReadByte();
        if (byteCount > MaxAddressBytes)
        {
            throw new NetworkReplicationException($"Member address cannot exceed {MaxAddressBytes} UTF-8 bytes.");
        }

        var bytes = reader.ReadBytes(byteCount);
        if (bytes.Length != byteCount)
        {
            throw new NetworkReplicationException("Replication message payload is truncated.");
        }

        return Encoding.UTF8.GetString(bytes);
    }
}
