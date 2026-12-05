namespace LuauEngine.Assets;

public readonly record struct AssetId(Guid Value)
{
    public static AssetId New()
    {
        return new AssetId(Guid.NewGuid());
    }

    public static AssetId Parse(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (!Guid.TryParseExact(value, "D", out Guid guid) || guid == Guid.Empty)
        {
            throw new FormatException("Asset ID '" + value + "' is not a non-empty GUID in D format.");
        }

        return new AssetId(guid);
    }

    public override string ToString()
    {
        return Value.ToString("D");
    }
}
