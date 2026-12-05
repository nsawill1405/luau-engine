namespace LuauEngine.Assets;

public class AssetMetaException : Exception
{
    public AssetMetaException(string message)
        : base(message)
    {
    }
}

public class AssetImportException : Exception
{
    public AssetImportException(string message)
        : base(message)
    {
    }

    public AssetImportException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
