namespace LuauEngine.Networking;

// the client-side copy of every synced script instance field, keyed the same way as on the wire.
// clients never apply it to their running instances; it exists so a migration can hand the values
// back to the instances that start on the new host
public sealed class ScriptStateStore
{
    private readonly Dictionary<ScriptInstanceStateKey, Dictionary<string, ScriptStateValue>> values = new();

    public void Apply(IEnumerable<ScriptInstanceStateUpdate> updates)
    {
        ArgumentNullException.ThrowIfNull(updates);
        foreach (ScriptInstanceStateUpdate update in updates)
        {
            if (!values.TryGetValue(update.Key, out Dictionary<string, ScriptStateValue>? fields))
            {
                fields = new Dictionary<string, ScriptStateValue>(StringComparer.Ordinal);
                values[update.Key] = fields;
            }

            foreach (KeyValuePair<string, ScriptStateValue> field in update.Fields)
            {
                fields[field.Key] = field.Value;
            }
        }
    }

    public IReadOnlyDictionary<string, ScriptStateValue>? Lookup(ScriptInstanceStateKey key)
    {
        if (!values.TryGetValue(key, out Dictionary<string, ScriptStateValue>? fields))
        {
            return null;
        }

        return fields;
    }

    public IReadOnlyList<ScriptInstanceStateUpdate> Snapshot()
    {
        List<ScriptInstanceStateUpdate> snapshot = new();
        foreach (KeyValuePair<ScriptInstanceStateKey, Dictionary<string, ScriptStateValue>> pair in values)
        {
            snapshot.Add(new ScriptInstanceStateUpdate(
                pair.Key,
                new Dictionary<string, ScriptStateValue>(pair.Value, StringComparer.Ordinal)));
        }

        return snapshot;
    }
}
