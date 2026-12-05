namespace LuauEngine.Physics;

// narrow phase callbacks can run on worker threads, so every access is locked
internal sealed class ContactCollector
{
    private readonly object _gate = new();
    private readonly HashSet<ContactPair> _pairs = new();

    public void Clear()
    {
        lock (_gate)
        {
            _pairs.Clear();
        }
    }

    public void Record(ContactPair pair)
    {
        lock (_gate)
        {
            _pairs.Add(pair);
        }
    }

    public HashSet<ContactPair> Snapshot()
    {
        lock (_gate)
        {
            return new HashSet<ContactPair>(_pairs);
        }
    }
}
