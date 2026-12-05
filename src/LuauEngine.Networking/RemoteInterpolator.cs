using LuauEngine.Scene;

namespace LuauEngine.Networking;

internal sealed class RemoteInterpolator
{
    private readonly InterpolationSettings _settings;
    private readonly RemoteTransformBuffer _buffer;
    private uint? _lastReceivedSnapshotTick;
    private uint? _previousDistinctSnapshotTick;
    private uint? _newestSnapshotTick;
    private bool _clockInitialized;

    public RemoteInterpolator(InterpolationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _buffer = new RemoteTransformBuffer(settings.MaxSamplesPerEntity);
    }

    public double RenderTick { get; private set; }

    public IReadOnlyList<TransformSnapshotEntry> ReceiveSnapshot(
        TransformSnapshot snapshot,
        IReadOnlyList<TransformSnapshotEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(entries);
        if (!_clockInitialized)
        {
            RenderTick = snapshot.Tick - _settings.DelayTicks;
            _clockInitialized = true;
        }

        if (_newestSnapshotTick == null || snapshot.Tick > _newestSnapshotTick.Value)
        {
            _newestSnapshotTick = snapshot.Tick;
        }

        if (_lastReceivedSnapshotTick != snapshot.Tick)
        {
            _previousDistinctSnapshotTick = _lastReceivedSnapshotTick;
            _lastReceivedSnapshotTick = snapshot.Tick;
        }

        var firstSamples = new List<TransformSnapshotEntry>();
        foreach (var entry in entries)
        {
            var isFirstSample = !_buffer.Contains(entry.NetworkId);
            if (_previousDistinctSnapshotTick != null &&
                _buffer.TryGetNewestSample(entry.NetworkId, out var newestSample) &&
                newestSample!.Tick < _previousDistinctSnapshotTick.Value)
            {
                _buffer.AddSample(
                    entry.NetworkId,
                    _previousDistinctSnapshotTick.Value,
                    newestSample.Position,
                    newestSample.RotationDegrees,
                    newestSample.Scale);
            }

            _buffer.AddSample(
                entry.NetworkId,
                snapshot.Tick,
                entry.Position,
                entry.RotationDegrees,
                entry.Scale);
            if (isFirstSample)
            {
                firstSamples.Add(entry);
            }
        }

        return firstSamples;
    }

    public void Advance(double elapsedTicks, Func<uint, TransformComponent?> getTransform)
    {
        ArgumentNullException.ThrowIfNull(getTransform);
        if (!_clockInitialized || _newestSnapshotTick == null)
        {
            return;
        }

        RenderTick += elapsedTicks;
        var newestTick = (double)_newestSnapshotTick.Value;
        var targetTick = newestTick - _settings.DelayTicks;
        if (RenderTick > newestTick || RenderTick < newestTick - 2.0 * _settings.DelayTicks)
        {
            RenderTick = targetTick;
        }

        foreach (var networkId in _buffer.NetworkIds)
        {
            var transform = getTransform(networkId);
            if (transform == null ||
                !_buffer.TrySample(
                    networkId,
                    RenderTick,
                    out var position,
                    out var rotationDegrees,
                    out var scale))
            {
                continue;
            }

            transform.Position = position;
            transform.RotationDegrees = rotationDegrees;
            transform.Scale = scale;
        }
    }

    public void RetainOnly(IReadOnlySet<uint> networkIds)
    {
        _buffer.RetainOnly(networkIds);
    }

    public void Clear()
    {
        _buffer.Clear();
        _lastReceivedSnapshotTick = null;
        _previousDistinctSnapshotTick = null;
        _newestSnapshotTick = null;
        _clockInitialized = false;
        RenderTick = 0.0;
    }
}
