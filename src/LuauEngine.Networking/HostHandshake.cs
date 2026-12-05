using System.Diagnostics;
using LiteNetLib;

namespace LuauEngine.Networking;

internal sealed class HostHandshake
{
    public HostHandshake(NetPeer peer, byte[] clientPublicKey, byte[] hostPublicKey, SessionKeys keys)
    {
        Peer = peer;
        ClientPublicKey = clientPublicKey;
        HostPublicKey = hostPublicKey;
        Keys = keys;
        StartedAt = Stopwatch.GetTimestamp();
    }

    public NetPeer Peer { get; }

    public byte[] ClientPublicKey { get; }

    public byte[] HostPublicKey { get; }

    public SessionKeys Keys { get; }

    public long StartedAt { get; }
}
