using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private const string EmptyAssetsText =
        "No project. Save the scene inside a folder with an assets/ directory.";

    [ObservableProperty]
    private bool isAssetEmptyStateVisible = true;

    public string AssetEmptyStateText => EmptyAssetsText;

    // null until the scene is saved or opened inside a folder with an assets/ directory
    public AssetDatabase? ProjectAssets => assetDatabase;

    [RelayCommand]
    private void RefreshAssets()
    {
        RefreshAssetDatabase(logResults: true);
    }

    private void UpdateAssetProjectFromScenePath(string scenePath)
    {
        string? projectRoot = AssetDatabase.FindProjectRoot(scenePath);
        if (projectRoot is null)
        {
            assetProjectRoot = null;
            assetDatabase = null;
            ReplaceAssets(Array.Empty<AssetRecord>());
            return;
        }

        if (assetDatabase is null || !string.Equals(assetProjectRoot, projectRoot, StringComparison.Ordinal))
        {
            assetProjectRoot = projectRoot;
            StartHotReloader(projectRoot);
            assetDatabase = new AssetDatabase(projectRoot);
        }

        RefreshAssetDatabase(logResults: false);
    }

    private void RefreshAssetDatabase(bool logResults)
    {
        if (assetDatabase is null)
        {
            ReplaceAssets(Array.Empty<AssetRecord>());
            if (logResults)
            {
                LogWarning("No asset project. Save the scene inside a folder with an assets/ directory.");
            }

            return;
        }

        AssetRefreshResult result = assetDatabase.Refresh();
        ReplaceAssets(assetDatabase.Assets);
        if (assetProjectRoot is not null)
        {
            Services.LuauWorkspaceConfigurator.EnsureWorkspaceConfigured(assetProjectRoot, Document, assetDatabase);
        }
        if (!logResults)
        {
            return;
        }

        LogInfo(
            "Refreshed assets: " + result.Added.Count + " added, " +
            result.Removed.Count + " removed, " + result.Moved.Count + " moved, " +
            result.Orphaned.Count + " orphaned, " + result.Conflicts.Count + " conflicts, " +
            result.Errors.Count + " errors.");
        foreach (AssetRefreshError error in result.Errors)
        {
            LogError("Asset error in " + error.RelativePath + ": " + error.Message);
        }

        foreach (AssetIdConflict conflict in result.Conflicts)
        {
            LogError(
                "Asset ID conflict " + conflict.Id + " in " +
                string.Join(", ", conflict.RelativePaths) + ".");
        }

        foreach (OrphanedAssetMeta orphan in result.Orphaned)
        {
            LogWarning("Orphaned asset meta " + orphan.MetaPath + ".");
        }
    }

    private void ReplaceAssets(IReadOnlyList<AssetRecord> records)
    {
        allAssets.Clear();
        foreach (AssetRecord record in records)
        {
            allAssets.Add(new AssetItem(
                record.Id,
                record.Type,
                Path.GetFileNameWithoutExtension(record.RelativePath),
                DisplayNameFor(record.Type),
                record.RelativePath));
        }

        IsAssetEmptyStateVisible = records.Count == 0;
        UpdateFilteredAssets();
        RebuildAssetBrowser();
        RebuildComponentEditors();
        AdvanceSceneVersion();
    }

    private void UpdateFilteredAssets()
    {
        FilteredAssets.Clear();
        foreach (AssetItem asset in allAssets)
        {
            bool matchesName = asset.Name.Contains(AssetFilter, StringComparison.OrdinalIgnoreCase);
            bool matchesPath = asset.Path.Contains(AssetFilter, StringComparison.OrdinalIgnoreCase);
            if (matchesName || matchesPath)
            {
                FilteredAssets.Add(asset);
            }
        }

        if (HasAssetProject)
        {
            RebuildCurrentFolderEntries();
        }
    }

    private static string DisplayNameFor(AssetType type)
    {
        return type switch
        {
            AssetType.Script => "Luau Script",
            AssetType.Scene => "Scene",
            AssetType.Texture => "Texture",
            AssetType.Mesh => "Mesh",
            AssetType.Audio => "Audio",
            AssetType.Material => "Material",
            AssetType.Shader => "Shader",
            AssetType.PostEffect => "Post Effect",
            AssetType.Prefab => "Prefab",
            AssetType.InputMap => "Input Map",
            AssetType.Tileset => "Tileset",
            AssetType.SpriteAnimation => "Sprite Animation",
            _ => type.ToString()
        };
    }
}
