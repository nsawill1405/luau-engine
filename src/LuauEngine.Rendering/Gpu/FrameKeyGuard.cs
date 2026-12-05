namespace LuauEngine.Rendering;

// one cache key must map to one data instance per frame, otherwise the second upload would replace the first mid-frame
internal sealed class FrameKeyGuard
{
    private readonly Dictionary<object, object> _dataByKey = new();

    public void Check(object key, object data)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(data);
        if (!_dataByKey.TryGetValue(key, out object? existing))
        {
            _dataByKey.Add(key, data);
            return;
        }

        if (!ReferenceEquals(existing, data))
        {
            throw new ArgumentException(
                "Render key '" + key + "' is used with two different data instances in one frame.");
        }
    }
}
