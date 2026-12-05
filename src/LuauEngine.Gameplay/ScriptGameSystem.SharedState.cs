using LuauEngine.Networking;

namespace LuauEngine.Gameplay;

public sealed partial class ScriptGameSystem
{
    // raised for every state.set key, so network play can ship diffs without polling the dictionary
    public event Action<string>? SharedStateChanged;

    public IReadOnlyDictionary<string, object?> SharedState => sharedState;

    // converts the engine-owned shared state into the wire shape; violations of the wire caps throw
    public static Dictionary<string, SharedStateValue> ToWireDiff(
        IEnumerable<string> keys, IReadOnlyDictionary<string, object?> state)
    {
        Dictionary<string, SharedStateValue> diff = new(StringComparer.Ordinal);
        foreach (string key in keys)
        {
            diff[key] = ToWireValue(key, state);
        }

        return diff;
    }

    public static Dictionary<string, SharedStateValue> ToWireDiff(IReadOnlyDictionary<string, object?> state)
    {
        return ToWireDiff(state.Keys, state);
    }

    // client side: replicated entries land in the same store scripts read with state.get
    public void ApplyReplicatedState(IReadOnlyDictionary<string, SharedStateValue> entries)
    {
        foreach (KeyValuePair<string, SharedStateValue> entry in entries)
        {
            switch (entry.Value.Kind)
            {
                case SharedStateValueKind.Number:
                    sharedState[entry.Key] = entry.Value.Number;
                    break;
                case SharedStateValueKind.String:
                    sharedState[entry.Key] = entry.Value.Text ?? string.Empty;
                    break;
                case SharedStateValueKind.Boolean:
                    sharedState[entry.Key] = entry.Value.Flag;
                    break;
                case SharedStateValueKind.Removed:
                    sharedState.Remove(entry.Key);
                    break;
            }
        }
    }

    private static SharedStateValue ToWireValue(string key, IReadOnlyDictionary<string, object?> state)
    {
        if (!state.TryGetValue(key, out object? value) || value is null)
        {
            return SharedStateValue.RemovedEntry;
        }

        return value switch
        {
            double number => SharedStateValue.FromNumber(number),
            string text => SharedStateValue.FromString(text),
            bool boolean => SharedStateValue.FromBoolean(boolean),
            _ => throw new InvalidOperationException(
                "Shared state key '" + key + "' holds a value type that cannot replicate.")
        };
    }
}
