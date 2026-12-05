namespace LuauEngine.Assets;

public sealed record AssetMove(
    AssetId Id,
    string PreviousRelativePath,
    string RelativePath,
    AssetType Type);

public sealed record OrphanedAssetMeta(string MetaPath, AssetId? Id);

public sealed record AssetIdConflict(AssetId Id, IReadOnlyList<string> RelativePaths);

public sealed record AssetRefreshError(string RelativePath, string Message);

public sealed record AssetRefreshResult(
    IReadOnlyList<AssetRecord> Added,
    IReadOnlyList<AssetRecord> Removed,
    IReadOnlyList<AssetMove> Moved,
    IReadOnlyList<OrphanedAssetMeta> Orphaned,
    IReadOnlyList<AssetIdConflict> Conflicts,
    IReadOnlyList<AssetRefreshError> Errors)
{
    public static AssetRefreshResult Empty { get; } = new AssetRefreshResult(
        Array.Empty<AssetRecord>(),
        Array.Empty<AssetRecord>(),
        Array.Empty<AssetMove>(),
        Array.Empty<OrphanedAssetMeta>(),
        Array.Empty<AssetIdConflict>(),
        Array.Empty<AssetRefreshError>());
}
