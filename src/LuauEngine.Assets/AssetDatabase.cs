using LuauEngine.Scene;

namespace LuauEngine.Assets;

public sealed partial class AssetDatabase
{
    private readonly string projectRoot;
    private readonly string assetsRoot;
    private readonly Dictionary<AssetId, CachedAsset> cache = new();
    private List<AssetRecord> assets = new();

    public AssetDatabase(string projectRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectRoot);
        this.projectRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(projectRoot));
        assetsRoot = Path.Combine(this.projectRoot, "assets");
        if (!Directory.Exists(assetsRoot))
        {
            throw new DirectoryNotFoundException(
                "Project root '" + this.projectRoot + "' does not contain an assets directory.");
        }
    }

    public IReadOnlyList<AssetRecord> Assets => assets;

    public AssetRefreshResult Refresh()
    {
        SourceScan sourceScan = ScanSources();
        OrphanScan orphanScan = FindOrphanedMetas(sourceScan);
        ConflictResolution conflictResolution = ResolveConflicts(sourceScan);
        RefreshDiff diff = DiffAgainstPrevious(
            assets,
            conflictResolution.ScannedAssets,
            conflictResolution.ConflictedIds);
        List<AssetRefreshError> errors = sourceScan.Errors
            .Concat(orphanScan.Errors)
            .ToList();

        assets = conflictResolution.ScannedAssets;
        return new AssetRefreshResult(
            diff.Added,
            diff.Removed,
            diff.Moved,
            orphanScan.Orphaned,
            conflictResolution.Conflicts,
            errors);
    }

    public bool TryGetRecord(AssetId id, out AssetRecord record)
    {
        AssetRecord? found = assets.FirstOrDefault(candidate => candidate.Id == id);
        record = found!;
        return found is not null;
    }

    public bool TryGetId(string relativePath, out AssetId id)
    {
        string normalizedPath = NormalizeRelativePath(relativePath);
        AssetRecord? found = assets.FirstOrDefault(
            candidate => string.Equals(candidate.RelativePath, normalizedPath, StringComparison.Ordinal));
        id = found?.Id ?? default;
        return found is not null;
    }

    public T Load<T>(AssetId id)
    {
        if (!TryGetRecord(id, out AssetRecord record))
        {
            throw new KeyNotFoundException("Asset '" + id + "' is not in the asset database.");
        }

        Type expectedType = RuntimeTypeFor(record.Type);
        if (typeof(T) != expectedType)
        {
            throw new InvalidOperationException(
                "Asset '" + record.RelativePath + "' is " + record.Type + " and cannot be loaded as " +
                typeof(T).Name + ".");
        }

        string sourcePath = ToFullPath(record.RelativePath);
        long writeTimeTicks = File.GetLastWriteTimeUtc(sourcePath).Ticks;
        if (cache.TryGetValue(id, out CachedAsset? cached) &&
            cached.WriteTimeTicks == writeTimeTicks &&
            cached.Value is T cachedValue)
        {
            return cachedValue;
        }

        object loaded = LoadRuntimeData(record, sourcePath);
        cache[id] = new CachedAsset(writeTimeTicks, loaded);
        return (T)loaded;
    }

    public static string? FindProjectRoot(string startPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startPath);
        string fullPath = Path.GetFullPath(startPath);
        string? currentPath;
        if (Directory.Exists(fullPath))
        {
            currentPath = fullPath;
        }
        else if (File.Exists(fullPath))
        {
            currentPath = Path.GetDirectoryName(fullPath);
        }
        else
        {
            currentPath = Path.HasExtension(fullPath)
                ? Path.GetDirectoryName(fullPath)
                : fullPath;
        }

        while (!string.IsNullOrEmpty(currentPath))
        {
            if (Directory.Exists(Path.Combine(currentPath, "assets")))
            {
                return Path.TrimEndingDirectorySeparator(currentPath);
            }

            currentPath = Path.GetDirectoryName(currentPath);
        }

        return null;
    }

    private static object LoadRuntimeData(AssetRecord record, string sourcePath)
    {
        return record.Type switch
        {
            AssetType.Script => Importers.ScriptImporter.Import(sourcePath),
            AssetType.Scene => SceneSerializer.Deserialize(File.ReadAllText(sourcePath)),
            AssetType.Texture => Importers.TextureImporter.Import(sourcePath),
            AssetType.Mesh => ImportMesh(sourcePath),
            AssetType.Audio => Importers.WavAudioImporter.Import(sourcePath),
            AssetType.Material => Importers.MaterialImporter.Import(sourcePath),
            AssetType.Shader => Importers.ShaderImporter.Import(sourcePath),
            AssetType.PostEffect => Importers.PostEffectImporter.Import(sourcePath),
            AssetType.Prefab => new PrefabData(SceneSerializer.Deserialize(File.ReadAllText(sourcePath))),
            AssetType.InputMap => Importers.InputMapImporter.Import(sourcePath),
            AssetType.Tileset => Importers.TilesetImporter.Import(sourcePath),
            AssetType.SpriteAnimation => Importers.SpriteAnimationImporter.Import(sourcePath),
            _ => throw new AssetImportException("Unsupported asset type " + record.Type + ".")
        };
    }

    private static object ImportMesh(string sourcePath)
    {
        string extension = Path.GetExtension(sourcePath);
        bool gltf = extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".glb", StringComparison.OrdinalIgnoreCase);
        return gltf ? Importers.GltfMeshImporter.Import(sourcePath) : Importers.ObjMeshImporter.Import(sourcePath);
    }

    private static Type RuntimeTypeFor(AssetType type)
    {
        return type switch
        {
            AssetType.Script => typeof(ScriptSource),
            AssetType.Scene => typeof(SceneDocument),
            AssetType.Texture => typeof(TextureData),
            AssetType.Mesh => typeof(MeshData),
            AssetType.Audio => typeof(AudioClipData),
            AssetType.Material => typeof(MaterialData),
            AssetType.Shader => typeof(ShaderData),
            AssetType.PostEffect => typeof(PostEffectData),
            AssetType.Prefab => typeof(PrefabData),
            AssetType.InputMap => typeof(LuauEngine.Runtime.InputMap),
            AssetType.Tileset => typeof(TilesetData),
            AssetType.SpriteAnimation => typeof(SpriteAnimationData),
            _ => throw new AssetImportException("Unsupported asset type " + type + ".")
        };
    }

    private string ToProjectRelativePath(string fullPath)
    {
        return NormalizeRelativePath(Path.GetRelativePath(projectRoot, fullPath));
    }

    private string ToFullPath(string relativePath)
    {
        return Path.GetFullPath(Path.Combine(projectRoot, relativePath));
    }

    private static string NormalizeRelativePath(string path)
    {
        return path.Replace(Path.DirectorySeparatorChar, '/').Replace(Path.AltDirectorySeparatorChar, '/');
    }

    private sealed record CachedAsset(long WriteTimeTicks, object Value);
}
