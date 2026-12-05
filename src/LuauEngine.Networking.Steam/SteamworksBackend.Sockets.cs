using System.Runtime.InteropServices;
using Steamworks;

namespace LuauEngine.Networking.Steam;

internal sealed partial class SteamworksBackend
{
    private const int MaxMessagesPerReceive = 64;

    public uint CreateListenSocket()
    {
        var options = Array.Empty<SteamNetworkingConfigValue_t>();
        return SteamNetworkingSockets.CreateListenSocketP2P(0, 0, options).m_HSteamListenSocket;
    }

    public void CloseListenSocket(uint listenSocket)
    {
        SteamNetworkingSockets.CloseListenSocket(new HSteamListenSocket(listenSocket));
    }

    public uint ConnectP2P(ulong remoteSteamId)
    {
        var identity = new SteamNetworkingIdentity();
        identity.SetSteamID64(remoteSteamId);
        var options = Array.Empty<SteamNetworkingConfigValue_t>();
        return SteamNetworkingSockets.ConnectP2P(ref identity, 0, 0, options).m_HSteamNetConnection;
    }

    public bool AcceptConnection(uint connection)
    {
        var result = SteamNetworkingSockets.AcceptConnection(new HSteamNetConnection(connection));
        return result == EResult.k_EResultOK;
    }

    public void CloseConnection(uint connection, int endReason, bool linger)
    {
        SteamNetworkingSockets.CloseConnection(new HSteamNetConnection(connection), endReason, string.Empty, linger);
    }

    public bool SendMessage(uint connection, byte[] payload, bool reliable)
    {
        // snapshots should leave right away, so unreliable sends skip nagle
        var flags = reliable
            ? Constants.k_nSteamNetworkingSend_Reliable
            : Constants.k_nSteamNetworkingSend_UnreliableNoNagle;
        var pinnedPayload = GCHandle.Alloc(payload, GCHandleType.Pinned);
        try
        {
            var result = SteamNetworkingSockets.SendMessageToConnection(
                new HSteamNetConnection(connection),
                pinnedPayload.AddrOfPinnedObject(),
                (uint)payload.Length,
                flags,
                out _);
            return result == EResult.k_EResultOK;
        }
        finally
        {
            pinnedPayload.Free();
        }
    }

    public IReadOnlyList<byte[]> ReceiveMessages(uint connection)
    {
        var handle = new HSteamNetConnection(connection);
        var messagePointers = new IntPtr[MaxMessagesPerReceive];
        var messages = new List<byte[]>();
        while (true)
        {
            var count = SteamNetworkingSockets.ReceiveMessagesOnConnection(
                handle,
                messagePointers,
                MaxMessagesPerReceive);
            for (var index = 0; index < count; index++)
            {
                messages.Add(CopyAndRelease(messagePointers[index]));
            }

            if (count < MaxMessagesPerReceive)
            {
                return messages;
            }
        }
    }

    public int? GetPingMs(uint connection)
    {
        var status = new SteamNetConnectionRealTimeStatus_t();
        var laneStatus = new SteamNetConnectionRealTimeLaneStatus_t();
        var result = SteamNetworkingSockets.GetConnectionRealTimeStatus(
            new HSteamNetConnection(connection),
            ref status,
            0,
            ref laneStatus);
        return result == EResult.k_EResultOK ? status.m_nPing : null;
    }

    private void HandleConnectionStatusChanged(SteamNetConnectionStatusChangedCallback_t callback)
    {
        var info = callback.m_info;
        var status = new SteamConnectionStatus(
            callback.m_hConn.m_HSteamNetConnection,
            info.m_identityRemote.GetSteamID64(),
            info.m_hListenSocket.m_HSteamListenSocket,
            ToConnectionState(info.m_eState),
            info.m_eEndReason);
        ConnectionStatusChanged?.Invoke(status);
    }

    private static byte[] CopyAndRelease(IntPtr messagePointer)
    {
        var message = SteamNetworkingMessage_t.FromIntPtr(messagePointer);
        var payload = new byte[message.m_cbSize];
        Marshal.Copy(message.m_pData, payload, 0, message.m_cbSize);
        SteamNetworkingMessage_t.Release(messagePointer);
        return payload;
    }

    private static SteamConnectionState ToConnectionState(ESteamNetworkingConnectionState state)
    {
        return state switch
        {
            ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting =>
                SteamConnectionState.Connecting,
            ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_FindingRoute =>
                SteamConnectionState.Connecting,
            ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected =>
                SteamConnectionState.Connected,
            ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer =>
                SteamConnectionState.ClosedByPeer,
            ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally =>
                SteamConnectionState.ProblemDetected,
            _ => SteamConnectionState.None
        };
    }
}
