using System.Security.Cryptography;
using LiteNetLib.Utils;

namespace LuauEngine.Networking;

internal static class MemberTokens
{
    public const int TokenBytes = 16;
    public const int MembershipBytes = TokenBytes + sizeof(ushort);

    public static Guid Generate()
    {
        var tokenBytes = RandomNumberGenerator.GetBytes(TokenBytes);
        return new Guid(tokenBytes);
    }

    public static void WriteMembership(NetDataWriter writer, Guid memberToken, int? migrationPort)
    {
        // port zero means this member cannot take over as host
        var advertisedPort = (ushort)(migrationPort ?? 0);
        writer.Put(memberToken.ToByteArray());
        writer.Put(advertisedPort);
    }

    public static byte[] EncodeMembership(Guid memberToken, int? migrationPort)
    {
        var writer = new NetDataWriter();
        WriteMembership(writer, memberToken, migrationPort);
        return writer.CopyData();
    }

    public static bool TryDecodeMembership(byte[] membership, out Guid memberToken, out int? migrationPort)
    {
        var reader = new NetDataReader(membership);
        return TryReadMembership(reader, out memberToken, out migrationPort);
    }

    public static bool TryReadMembership(
        NetDataReader reader,
        out Guid memberToken,
        out int? migrationPort)
    {
        memberToken = Guid.Empty;
        migrationPort = null;
        if (reader.AvailableBytes != MembershipBytes)
        {
            return false;
        }

        var tokenBytes = new byte[TokenBytes];
        reader.GetBytes(tokenBytes, TokenBytes);
        var advertisedPort = reader.GetUShort();
        memberToken = new Guid(tokenBytes);
        migrationPort = advertisedPort == 0 ? null : advertisedPort;
        return true;
    }
}
