namespace LuauEngine.Networking;

public enum SharedStateValueKind : byte
{
    Number = 1,
    String = 2,
    Boolean = 3,
    Removed = 4,
}

// one replicated shared-state entry; Removed means the key left the host's state
public sealed record SharedStateValue(SharedStateValueKind Kind, double Number, string? Text, bool Flag)
{
    public static SharedStateValue FromNumber(double value)
    {
        return new SharedStateValue(SharedStateValueKind.Number, value, null, false);
    }

    public static SharedStateValue FromString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new SharedStateValue(SharedStateValueKind.String, 0.0, value, false);
    }

    public static SharedStateValue FromBoolean(bool value)
    {
        return new SharedStateValue(SharedStateValueKind.Boolean, 0.0, null, value);
    }

    public static readonly SharedStateValue RemovedEntry = new(SharedStateValueKind.Removed, 0.0, null, false);
}
