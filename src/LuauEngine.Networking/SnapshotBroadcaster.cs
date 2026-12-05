using LuauEngine.Scene;

namespace LuauEngine.Networking;

internal sealed class SnapshotBroadcaster
{
    private readonly INetworkHostTransport _host;
    private readonly SnapshotChangeTracker _snapshotTracker;

    public SnapshotBroadcaster(INetworkHostTransport host, SnapshotSettings settings)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(settings);
        _host = host;
        _snapshotTracker = new SnapshotChangeTracker(settings);
    }

    public SnapshotStats LastSnapshotStats { get; private set; } = new(0, true, 0, 0, 0);

    public void RequireKeyframe()
    {
        _snapshotTracker.RequireKeyframe();
    }

    public bool IsDue(uint tick)
    {
        return _snapshotTracker.IsDue(tick);
    }

    public void SendSnapshot(
        EcsWorld world,
        uint tick,
        Func<int, uint> getLastProcessedInputSequence)
    {
        var currentEntries = CollectSnapshotEntries(world);
        var (isKeyframe, entries) = _snapshotTracker.SelectEntries(tick, currentEntries);
        var packetCount = 0;
        var byteCount = 0;
        foreach (var peerId in _host.PeerIds.OrderBy(peerId => peerId).ToList())
        {
            var maxPayloadBytes = _host.GetMaxSequencedPayloadSize(peerId);
            var lastProcessedInputSequence = getLastProcessedInputSequence(peerId);
            var packets = TransformSnapshotMessages.WriteSnapshotPackets(
                tick,
                lastProcessedInputSequence,
                entries,
                maxPayloadBytes);
            foreach (var packet in packets)
            {
                _host.SendSequenced(peerId, packet);
                packetCount++;
                byteCount += packet.Length;
            }
        }

        LastSnapshotStats = new SnapshotStats(
            tick,
            isKeyframe,
            entries.Count,
            packetCount,
            byteCount);
    }

    private static List<TransformSnapshotEntry> CollectSnapshotEntries(EcsWorld world)
    {
        var entries = new List<TransformSnapshotEntry>();
        foreach (var (entity, identity) in world.Query<NetworkIdentityComponent>())
        {
            if (!world.TryGetComponent(entity, out TransformComponent? transform) ||
                !world.TryGetComponent(entity, out NetworkReplicationComponent? replication) ||
                !replication.ReplicateTransform)
            {
                continue;
            }

            entries.Add(new TransformSnapshotEntry(
                identity.NetworkId.Value,
                transform.Position,
                transform.RotationDegrees,
                transform.Scale));
        }

        return entries.OrderBy(entry => entry.NetworkId).ToList();
    }
}
