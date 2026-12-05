using LuauEngine.Scene;

namespace LuauEngine.Networking;

internal sealed class RemoteTransformBuffer
{
    private readonly int _maxSamplesPerEntity;
    private readonly Dictionary<uint, List<RemoteTransformSample>> _samplesByNetworkId = new();

    public RemoteTransformBuffer(int maxSamplesPerEntity)
    {
        if (maxSamplesPerEntity < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(maxSamplesPerEntity));
        }

        _maxSamplesPerEntity = maxSamplesPerEntity;
    }

    public IEnumerable<uint> NetworkIds => _samplesByNetworkId.Keys.OrderBy(networkId => networkId);

    public bool Contains(uint networkId)
    {
        return _samplesByNetworkId.ContainsKey(networkId);
    }

    public void AddSample(
        uint networkId,
        uint tick,
        Vector3 position,
        Vector3 rotationDegrees,
        Vector3 scale)
    {
        if (!_samplesByNetworkId.TryGetValue(networkId, out var samples))
        {
            samples = new List<RemoteTransformSample>();
            _samplesByNetworkId.Add(networkId, samples);
        }

        var sample = new RemoteTransformSample(tick, position, rotationDegrees, scale);
        var insertIndex = samples.Count;
        for (var index = 0; index < samples.Count; index++)
        {
            if (samples[index].Tick == tick)
            {
                samples[index] = sample;
                insertIndex = -1;
                break;
            }

            if (samples[index].Tick > tick)
            {
                insertIndex = index;
                break;
            }
        }

        if (insertIndex >= 0)
        {
            samples.Insert(insertIndex, sample);
        }

        while (samples.Count > _maxSamplesPerEntity)
        {
            samples.RemoveAt(0);
        }
    }

    public bool TryGetNewestSample(uint networkId, out RemoteTransformSample? sample)
    {
        sample = null;
        if (!_samplesByNetworkId.TryGetValue(networkId, out var samples) || samples.Count == 0)
        {
            return false;
        }

        sample = samples[^1];
        return true;
    }

    public bool TrySample(
        uint networkId,
        double renderTick,
        out Vector3 position,
        out Vector3 rotationDegrees,
        out Vector3 scale)
    {
        position = Vector3.Zero;
        rotationDegrees = Vector3.Zero;
        scale = Vector3.Zero;
        if (!_samplesByNetworkId.TryGetValue(networkId, out var samples) || samples.Count == 0)
        {
            return false;
        }

        if (renderTick <= samples[0].Tick)
        {
            CopySample(samples[0], out position, out rotationDegrees, out scale);
            return true;
        }

        if (renderTick >= samples[^1].Tick)
        {
            CopySample(samples[^1], out position, out rotationDegrees, out scale);
            return true;
        }

        for (var index = 0; index < samples.Count - 1; index++)
        {
            var first = samples[index];
            var second = samples[index + 1];
            if (renderTick > second.Tick)
            {
                continue;
            }

            var amount = (renderTick - first.Tick) / (second.Tick - first.Tick);
            position = Lerp(first.Position, second.Position, amount);
            rotationDegrees = new Vector3(
                LerpAngle(first.RotationDegrees.X, second.RotationDegrees.X, amount),
                LerpAngle(first.RotationDegrees.Y, second.RotationDegrees.Y, amount),
                LerpAngle(first.RotationDegrees.Z, second.RotationDegrees.Z, amount));
            scale = Lerp(first.Scale, second.Scale, amount);
            return true;
        }

        return false;
    }

    public void RetainOnly(IReadOnlySet<uint> networkIds)
    {
        var staleNetworkIds = _samplesByNetworkId.Keys
            .Where(networkId => !networkIds.Contains(networkId))
            .ToList();
        foreach (var networkId in staleNetworkIds)
        {
            _samplesByNetworkId.Remove(networkId);
        }
    }

    public void Clear()
    {
        _samplesByNetworkId.Clear();
    }

    private static void CopySample(
        RemoteTransformSample sample,
        out Vector3 position,
        out Vector3 rotationDegrees,
        out Vector3 scale)
    {
        position = sample.Position;
        rotationDegrees = sample.RotationDegrees;
        scale = sample.Scale;
    }

    private static Vector3 Lerp(Vector3 first, Vector3 second, double amount)
    {
        return new Vector3(
            first.X + (second.X - first.X) * amount,
            first.Y + (second.Y - first.Y) * amount,
            first.Z + (second.Z - first.Z) * amount);
    }

    private static double LerpAngle(double first, double second, double amount)
    {
        var delta = PositiveModulo(second - first + 540.0, 360.0) - 180.0;
        return first + delta * amount;
    }

    private static double PositiveModulo(double value, double modulus)
    {
        return ((value % modulus) + modulus) % modulus;
    }
}
