using LiteNetLib;

namespace LuauEngine.Networking;

internal enum NetworkDisconnectReasonByte : byte
{
    Rejected = 1,
    ProtocolMismatch = 2,
    Kicked = 3,
    HostShutdown = 4,
    AuthenticationFailed = 5
}

internal static class NetworkDisconnectMapper
{
    internal static NetworkDisconnectReason Map(DisconnectInfo disconnectInfo)
    {
        return disconnectInfo.Reason switch
        {
            DisconnectReason.Timeout => NetworkDisconnectReason.Timeout,
            DisconnectReason.ConnectionFailed => NetworkDisconnectReason.ConnectionFailed,
            DisconnectReason.ConnectionRejected => MapRejection(disconnectInfo),
            DisconnectReason.RemoteConnectionClose => MapRemoteClose(disconnectInfo),
            DisconnectReason.DisconnectPeerCalled => NetworkDisconnectReason.LocalStop,
            _ => NetworkDisconnectReason.RemoteClosed
        };
    }

    private static NetworkDisconnectReason MapRejection(DisconnectInfo disconnectInfo)
    {
        var reasonByte = ReadReasonByte(disconnectInfo);
        return reasonByte switch
        {
            (byte)NetworkDisconnectReasonByte.ProtocolMismatch => NetworkDisconnectReason.ProtocolMismatch,
            (byte)NetworkDisconnectReasonByte.AuthenticationFailed => NetworkDisconnectReason.AuthenticationFailed,
            _ => NetworkDisconnectReason.Rejected
        };
    }

    private static NetworkDisconnectReason MapRemoteClose(DisconnectInfo disconnectInfo)
    {
        var reasonByte = ReadReasonByte(disconnectInfo);
        if (reasonByte == (byte)NetworkDisconnectReasonByte.Kicked)
        {
            return NetworkDisconnectReason.Kicked;
        }

        if (reasonByte == (byte)NetworkDisconnectReasonByte.HostShutdown)
        {
            return NetworkDisconnectReason.HostShutdown;
        }

        if (reasonByte == (byte)NetworkDisconnectReasonByte.AuthenticationFailed)
        {
            return NetworkDisconnectReason.AuthenticationFailed;
        }

        return NetworkDisconnectReason.RemoteClosed;
    }

    private static byte? ReadReasonByte(DisconnectInfo disconnectInfo)
    {
        var reader = disconnectInfo.AdditionalData;
        if (reader == null || reader.AvailableBytes < 1)
        {
            return null;
        }

        return reader.GetByte();
    }
}
