using LuauEngine.Assets;

namespace LuauEngine.Rendering;

// loads render assets by id and reports why a load failed instead of throwing
internal sealed class RenderAssetResolver
{
    private readonly AssetDatabase? _assets;

    public RenderAssetResolver(AssetDatabase? assets)
    {
        _assets = assets;
    }

    public bool TryLoad<T>(string assetKind, string idText, out AssetId id, out T data, out string problem)
        where T : class
    {
        id = default;
        data = null!;
        if (string.IsNullOrWhiteSpace(idText))
        {
            problem = "has no " + assetKind + " asset";
            return false;
        }

        if (!Guid.TryParseExact(idText, "D", out Guid guid) || guid == Guid.Empty)
        {
            problem = "has an invalid " + assetKind + " asset id '" + idText + "'";
            return false;
        }

        id = new AssetId(guid);
        return TryLoad(assetKind, id, out data, out problem);
    }

    public bool TryLoad<T>(string assetKind, AssetId id, out T data, out string problem)
        where T : class
    {
        data = null!;
        if (_assets is null)
        {
            problem = "uses " + assetKind + " asset " + id + " but no asset project is loaded";
            return false;
        }

        try
        {
            data = _assets.Load<T>(id);
            problem = string.Empty;
            return true;
        }
        catch (Exception exception) when (IsAssetLoadFailure(exception))
        {
            problem = "could not load " + assetKind + " asset " + id + " (" + exception.Message + ")";
            return false;
        }
    }

    private static bool IsAssetLoadFailure(Exception exception)
    {
        return exception is KeyNotFoundException
            or InvalidOperationException
            or AssetImportException
            or IOException
            or UnauthorizedAccessException;
    }
}
