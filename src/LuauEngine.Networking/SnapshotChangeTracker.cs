namespace LuauEngine.Networking;

internal sealed class SnapshotChangeTracker
{
    private readonly SnapshotSettings _settings;
    private readonly Dictionary<uint, TransformSnapshotEntry> _lastSentEntries = new();
    private uint? _lastSnapshotTick;
    private int _snapshotCount;
    private bool _keyframeRequired;

    public SnapshotChangeTracker(SnapshotSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
    }

    public bool IsDue(uint tick)
    {
        return _lastSnapshotTick == null ||
            unchecked(tick - _lastSnapshotTick.Value) >= (uint)_settings.TicksPerSnapshot;
    }

    public void RequireKeyframe()
    {
        _keyframeRequired = true;
    }

    public (bool IsKeyframe, IReadOnlyList<TransformSnapshotEntry> Entries) SelectEntries(
        uint tick,
        IReadOnlyList<TransformSnapshotEntry> currentEntries)
    {
        ArgumentNullException.ThrowIfNull(currentEntries);
        var currentNetworkIds = new HashSet<uint>();
        foreach (var entry in currentEntries)
        {
            currentNetworkIds.Add(entry.NetworkId);
        }

        var staleNetworkIds = _lastSentEntries.Keys
            .Where(networkId => !currentNetworkIds.Contains(networkId))
            .ToList();
        foreach (var networkId in staleNetworkIds)
        {
            _lastSentEntries.Remove(networkId);
        }

        var snapshotNumber = _snapshotCount + 1;
        var isKeyframe = _snapshotCount == 0 ||
            _keyframeRequired ||
            snapshotNumber % _settings.SnapshotsPerKeyframe == 0;
        var selectedEntries = new List<TransformSnapshotEntry>();
        foreach (var entry in currentEntries)
        {
            if (!isKeyframe &&
                _lastSentEntries.TryGetValue(entry.NetworkId, out var lastSentEntry) &&
                lastSentEntry == entry)
            {
                continue;
            }

            selectedEntries.Add(entry);
            _lastSentEntries[entry.NetworkId] = entry;
        }

        _snapshotCount = snapshotNumber;
        _lastSnapshotTick = tick;
        _keyframeRequired = false;
        return (isKeyframe, selectedEntries);
    }
}
