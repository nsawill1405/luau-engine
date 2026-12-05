namespace LuauEngine.Assets;

public sealed partial class AssetDatabase
{
    private SourceScan ScanSources()
    {
        List<AssetRefreshError> errors = new();
        Dictionary<AssetId, List<AssetRecord>> recordsById = new();
        HashSet<string> metaFilesWithSources = new(StringComparer.OrdinalIgnoreCase);
        foreach (string sourcePath in EnumerateSourceFiles())
        {
            ScanSource(sourcePath, recordsById, metaFilesWithSources, errors);
        }

        return new SourceScan(recordsById, metaFilesWithSources, errors);
    }

    private void ScanSource(
        string sourcePath,
        Dictionary<AssetId, List<AssetRecord>> recordsById,
        HashSet<string> metaFilesWithSources,
        List<AssetRefreshError> errors)
    {
        string relativePath = ToProjectRelativePath(sourcePath);
        AssetType sourceType = AssetTypes.TryFromPath(sourcePath, out AssetType foundType)
            ? foundType
            : throw new InvalidOperationException("Unsupported source file reached the asset scan.");
        string metaPath = sourcePath + ".meta";
        string metaRelativePath = ToProjectRelativePath(metaPath);
        metaFilesWithSources.Add(metaPath);
        AssetMeta? meta = ReadOrCreateMeta(metaPath, metaRelativePath, sourceType, errors);
        if (meta is null)
        {
            return;
        }

        if (meta.Type != sourceType)
        {
            errors.Add(new AssetRefreshError(
                metaRelativePath,
                "Asset meta importer '" + AssetTypes.ToImporterName(meta.Type) +
                "' does not match source type '" + AssetTypes.ToImporterName(sourceType) + "'."));
            return;
        }

        AssetRecord record = new(meta.Id, relativePath, sourceType);
        if (!recordsById.TryGetValue(meta.Id, out List<AssetRecord>? records))
        {
            records = new List<AssetRecord>();
            recordsById.Add(meta.Id, records);
        }

        records.Add(record);
    }

    private static AssetMeta? ReadOrCreateMeta(
        string metaPath,
        string metaRelativePath,
        AssetType sourceType,
        List<AssetRefreshError> errors)
    {
        if (!File.Exists(metaPath))
        {
            AssetMeta createdMeta = new(AssetId.New(), sourceType);
            File.WriteAllText(metaPath, AssetMeta.Write(createdMeta.Id, createdMeta.Type));
            return createdMeta;
        }

        try
        {
            return AssetMeta.Read(metaRelativePath, File.ReadAllText(metaPath));
        }
        catch (AssetMetaException exception)
        {
            errors.Add(new AssetRefreshError(metaRelativePath, exception.Message));
            return null;
        }
    }

    private OrphanScan FindOrphanedMetas(SourceScan sourceScan)
    {
        List<OrphanedAssetMeta> orphaned = new();
        List<AssetRefreshError> errors = new();
        foreach (string metaPath in EnumerateMetaFiles())
        {
            if (sourceScan.MetaFilesWithSources.Contains(metaPath))
            {
                continue;
            }

            string metaRelativePath = ToProjectRelativePath(metaPath);
            AssetId? id = null;
            try
            {
                id = AssetMeta.Read(metaRelativePath, File.ReadAllText(metaPath)).Id;
            }
            catch (AssetMetaException exception)
            {
                errors.Add(new AssetRefreshError(metaRelativePath, exception.Message));
            }

            orphaned.Add(new OrphanedAssetMeta(metaRelativePath, id));
        }

        return new OrphanScan(orphaned, errors);
    }

    private static ConflictResolution ResolveConflicts(SourceScan sourceScan)
    {
        List<AssetRecord> scannedAssets = new();
        List<AssetIdConflict> conflicts = new();
        HashSet<AssetId> conflictedIds = new();
        foreach (KeyValuePair<AssetId, List<AssetRecord>> pair in sourceScan.RecordsById
            .OrderBy(pair => pair.Key.Value))
        {
            if (pair.Value.Count <= 1)
            {
                scannedAssets.Add(pair.Value[0]);
                continue;
            }

            conflictedIds.Add(pair.Key);
            conflicts.Add(new AssetIdConflict(
                pair.Key,
                pair.Value
                    .Select(record => record.RelativePath)
                    .OrderBy(path => path, StringComparer.Ordinal)
                    .ToList()));
        }

        scannedAssets = scannedAssets.OrderBy(record => record.RelativePath, StringComparer.Ordinal).ToList();
        return new ConflictResolution(scannedAssets, conflicts, conflictedIds);
    }

    private static RefreshDiff DiffAgainstPrevious(
        IReadOnlyList<AssetRecord> previousAssets,
        IReadOnlyList<AssetRecord> scannedAssets,
        HashSet<AssetId> conflictedIds)
    {
        List<AssetRecord> added = new();
        List<AssetRecord> removed = new();
        List<AssetMove> moved = new();
        Dictionary<AssetId, AssetRecord> previousById = previousAssets.ToDictionary(record => record.Id);
        Dictionary<AssetId, AssetRecord> currentById = scannedAssets.ToDictionary(record => record.Id);
        foreach (AssetRecord record in scannedAssets)
        {
            if (!previousById.TryGetValue(record.Id, out AssetRecord? previous))
            {
                added.Add(record);
                continue;
            }

            if (previous.RelativePath != record.RelativePath)
            {
                moved.Add(new AssetMove(record.Id, previous.RelativePath, record.RelativePath, record.Type));
            }
        }

        foreach (AssetRecord previous in previousAssets)
        {
            if (!currentById.ContainsKey(previous.Id) && !conflictedIds.Contains(previous.Id))
            {
                removed.Add(previous);
            }
        }

        return new RefreshDiff(added, removed, moved);
    }

    private IEnumerable<string> EnumerateSourceFiles()
    {
        return Directory.EnumerateFiles(assetsRoot, "*", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
            .Where(path => AssetTypes.TryFromPath(path, out _))
            .OrderBy(path => path, StringComparer.Ordinal);
    }

    private IEnumerable<string> EnumerateMetaFiles()
    {
        return Directory.EnumerateFiles(assetsRoot, "*.meta", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal);
    }

    private sealed record SourceScan(
        Dictionary<AssetId, List<AssetRecord>> RecordsById,
        HashSet<string> MetaFilesWithSources,
        List<AssetRefreshError> Errors);

    private sealed record OrphanScan(
        List<OrphanedAssetMeta> Orphaned,
        List<AssetRefreshError> Errors);

    private sealed record ConflictResolution(
        List<AssetRecord> ScannedAssets,
        List<AssetIdConflict> Conflicts,
        HashSet<AssetId> ConflictedIds);

    private sealed record RefreshDiff(
        List<AssetRecord> Added,
        List<AssetRecord> Removed,
        List<AssetMove> Moved);
}
