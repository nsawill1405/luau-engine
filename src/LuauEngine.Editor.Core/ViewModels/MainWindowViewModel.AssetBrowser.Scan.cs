using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private void RebuildAssetBrowser()
    {
        AssetFolders.Clear();
        CurrentFolderEntries.Clear();
        AssetBreadcrumbs.Clear();
        OnPropertyChanged(nameof(HasAssetProject));

        if (!HasAssetProject || assetProjectRoot is null)
        {
            selectedAssetFolder = null;
            selectedAssetEntry = null;
            currentAssetFolderRelativePath = AssetsRootRelativePath;
            OnPropertyChanged(nameof(SelectedAssetFolder));
            OnPropertyChanged(nameof(SelectedAssetEntry));
            OnPropertyChanged(nameof(CanNavigateUpFolder));
            NavigateUpFolderCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(AssetFooterText));
            return;
        }

        string assetsFullPath = Path.Combine(assetProjectRoot, AssetsRootRelativePath);
        AssetFolderNode rootNode = AssetBrowserScanner.BuildFolderTree(
            "Assets",
            AssetsRootRelativePath,
            assetsFullPath);
        AssetFolders.Add(rootNode);

        AssetFolderNode targetFolder = FindFolderNode(AssetFolders, currentAssetFolderRelativePath) ?? rootNode;
        currentAssetFolderRelativePath = targetFolder.RelativePath;
        selectedAssetFolder = targetFolder;
        OnPropertyChanged(nameof(SelectedAssetFolder));
        OnPropertyChanged(nameof(CanNavigateUpFolder));
        NavigateUpFolderCommand.NotifyCanExecuteChanged();

        RebuildAssetBreadcrumbs();
        RebuildCurrentFolderEntries();
    }

    private void RebuildAssetBreadcrumbs()
    {
        AssetBreadcrumbs.Clear();
        if (!HasAssetProject)
        {
            return;
        }

        string[] parts = currentAssetFolderRelativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string runningPath = string.Empty;
        for (int index = 0; index < parts.Length; index++)
        {
            runningPath = index == 0 ? parts[index] : runningPath + "/" + parts[index];
            string label = index == 0 ? "Assets" : parts[index];
            bool isLast = index == parts.Length - 1;
            AssetBreadcrumbs.Add(new AssetBreadcrumbSegment(label, runningPath, isLast));
        }
    }

    private void RebuildCurrentFolderEntries()
    {
        string? previousSelection = SelectedAssetEntry?.RelativePath;
        CurrentFolderEntries.Clear();
        if (!HasAssetProject || assetProjectRoot is null)
        {
            OnPropertyChanged(nameof(AssetFooterText));
            return;
        }

        Dictionary<string, AssetItem> assetsByPath = allAssets.ToDictionary(
            item => AssetBrowserScanner.NormalizeRelativePath(item.Path),
            StringComparer.OrdinalIgnoreCase);

        string search = AssetFilter.Trim();
        List<AssetBrowserEntry> entries;
        if (!string.IsNullOrEmpty(search))
        {
            string assetsFullPath = Path.Combine(assetProjectRoot, AssetsRootRelativePath);
            entries = AssetBrowserScanner.SearchRecursively(assetProjectRoot, assetsFullPath, search, assetsByPath);
        }
        else
        {
            string? folderFullPath = CurrentAssetFolderFullPath();
            entries = folderFullPath is null
                ? new List<AssetBrowserEntry>()
                : AssetBrowserScanner.ListSingleFolder(assetProjectRoot, folderFullPath, assetsByPath);
        }

        foreach (AssetBrowserEntry entry in entries)
        {
            CurrentFolderEntries.Add(entry);
        }

        selectedAssetEntry = previousSelection is null
            ? null
            : CurrentFolderEntries.FirstOrDefault(
                entry => string.Equals(entry.RelativePath, previousSelection, StringComparison.OrdinalIgnoreCase));
        OnPropertyChanged(nameof(SelectedAssetEntry));
        OnPropertyChanged(nameof(AssetFooterText));
    }

    private static AssetFolderNode? FindFolderNode(IEnumerable<AssetFolderNode> nodes, string relativePath)
    {
        foreach (AssetFolderNode node in nodes)
        {
            if (string.Equals(node.RelativePath, relativePath, StringComparison.OrdinalIgnoreCase))
            {
                return node;
            }

            AssetFolderNode? match = FindFolderNode(node.Children, relativePath);
            if (match is not null)
            {
                return match;
            }
        }

        return null;
    }

    private static bool ExpandPathToFolder(IEnumerable<AssetFolderNode> nodes, string targetRelativePath)
    {
        foreach (AssetFolderNode node in nodes)
        {
            if (string.Equals(node.RelativePath, targetRelativePath, StringComparison.OrdinalIgnoreCase))
            {
                node.IsExpanded = true;
                return true;
            }

            if (ExpandPathToFolder(node.Children, targetRelativePath))
            {
                node.IsExpanded = true;
                return true;
            }
        }

        return false;
    }
}
