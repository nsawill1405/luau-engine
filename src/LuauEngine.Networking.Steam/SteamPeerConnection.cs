using System.Diagnostics;

namespace LuauEngine.Networking.Steam;

// one P2P connection plus the sequence counters that turn Steam's unreliable sends into sequenced ones
internal sealed class SteamPeerConnection
{
    private uint _lastSentSequence;
    private uint _lastReceivedSequence;
    private bool _hasReceivedSequence;

    public SteamPeerConnection(uint connection, ulong remoteSteamId)
    {
        Connection = connection;
        RemoteSteamId = remoteSteamId;
        OpenedAt = Stopwatch.GetTimestamp();
    }

    public uint Connection { get; }

    public ulong RemoteSteamId { get; }

    public long OpenedAt { get; }

    public uint NextSendSequence()
    {
        _lastSentSequence++;
        return _lastSentSequence;
    }

    // serial number comparison so the counter can wrap; anything not newer than the last one is stale
    public bool TryAcceptSequence(uint sequence)
    {
        if (_hasReceivedSequence && (int)(sequence - _lastReceivedSequence) <= 0)
        {
            return false;
        }

        _hasReceivedSequence = true;
        _lastReceivedSequence = sequence;
        return true;
    }
}
