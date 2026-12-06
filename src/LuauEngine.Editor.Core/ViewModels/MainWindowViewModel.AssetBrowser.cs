using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private const string AssetsRootRelativePath = "assets";
    private const double DefaultAssetTileSize = 84.0;
    private const double MinimumAssetTileSize = 56.0;
    private const double MaximumAssetTileSize = 120.0;

    private string currentAssetFolderRelativePath = AssetsRootRelativePath;
    private AssetFolderNode? selectedAssetFolder;
    private AssetBrowserEntry? selectedAssetEntry;
    private bool isAssetGridView = true;
    private double assetTileSize = DefaultAssetTileSize;

    public ObservableCollection<AssetFolderNode> AssetFolders { get; } = new();

    public ObservableCollection<AssetBrowserEntry> CurrentFolderEntries { get; } = new();

    public ObservableCollection<AssetBreadcrumbSegment> AssetBreadcrumbs { get; } = new();

    public bool HasAssetProject =>
        assetProjectRoot is not null && Directory.Exists(Path.Combine(assetProjectRoot, AssetsRootRelativePath));

    public bool CanNavigateUpFolder =>
        HasAssetProject &&
        !string.Equals(currentAssetFolderRelativePath, AssetsRootRelativePath, StringComparison.OrdinalIgnoreCase);

    public AssetFolderNode? SelectedAssetFolder
    {
        get => selectedAssetFolder;
        set
        {
            if (ReferenceEquals(selectedAssetFolder, value))
            {
                return;
            }

            selectedAssetFolder = value;
            OnPropertyChanged();
            if (value is not null)
            {
                currentAssetFolderRelativePath = value.RelativePath;
                RebuildAssetBreadcrumbs();
                RebuildCurrentFolderEntries();
                OnPropertyChanged(nameof(CanNavigateUpFolder));
                NavigateUpFolderCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(AssetFooterText));
            }
        }
    }

    public AssetBrowserEntry? SelectedAssetEntry
    {
        get => selectedAssetEntry;
        set
        {
            if (SetProperty(ref selectedAssetEntry, value))
            {
                OnPropertyChanged(nameof(HasSelectedAssetEntry));
                OnPropertyChanged(nameof(AssetFooterText));
                UpdateSelectedMaterialEditor();
            }
        }
    }

    public bool HasSelectedAssetEntry => SelectedAssetEntry is not null;

    public AssetBrowserEntry? FindAssetBrowserEntry(string relativePath)
    {
        string normalized = relativePath.Replace('\\', '/');
        foreach (AssetBrowserEntry entry in CurrentFolderEntries)
        {
            if (string.Equals(entry.RelativePath, normalized, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(entry.RelativePath, relativePath, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    public bool IsAssetGridView
    {
        get => isAssetGridView;
        set
        {
            if (SetProperty(ref isAssetGridView, value))
            {
                OnPropertyChanged(nameof(IsAssetListView));
            }
        }
    }

    public bool IsAssetListView => !IsAssetGridView;

    public double AssetTileSize
    {
        get => assetTileSize;
        set
        {
            double clamped = Math.Clamp(value, MinimumAssetTileSize, MaximumAssetTileSize);
            if (SetProperty(ref assetTileSize, clamped))
            {
                OnPropertyChanged(nameof(AssetTileIconBoxHeight));
                OnPropertyChanged(nameof(AssetTileIconSize));
                SavePreferences();
            }
        }
    }

    public double AssetTileIconBoxHeight => Math.Round(AssetTileSize * 0.62);

    public double AssetTileIconSize => Math.Round(AssetTileSize * 0.34);

    public string AssetFooterText
    {
        get
        {
            if (!HasAssetProject)
            {
                return "No project open";
            }

            if (SelectedAssetEntry is not null)
            {
                return SelectedAssetEntry.RelativePath + " · " + SelectedAssetEntry.KindLabel;
            }

            int count = CurrentFolderEntries.Count;
            string countText = count == 1 ? "1 item" : count + " items";
            if (!string.IsNullOrWhiteSpace(AssetFilter))
            {
                return "Search \"" + AssetFilter.Trim() + "\" · " + countText;
            }

            return currentAssetFolderRelativePath + " · " + countText;
        }
    }

    [RelayCommand]
    private void NavigateToFolder(string? relativePath)
    {
        if (!HasAssetProject || string.IsNullOrWhiteSpace(relativePath))
        {
            return;
        }

        string normalized = NormalizeAssetRelativePath(relativePath);
        AssetFolderNode? folder = FindFolderNode(AssetFolders, normalized);
        if (folder is null)
        {
            return;
        }

        if (!string.IsNullOrEmpty(AssetFilter))
        {
            AssetFilter = string.Empty;
        }

        ExpandPathToFolder(AssetFolders, normalized);
        SelectedAssetFolder = folder;
        SelectedAssetEntry = null;
    }

    [RelayCommand(CanExecute = nameof(CanNavigateUpFolder))]
    private void NavigateUpFolder()
    {
        if (!CanNavigateUpFolder)
        {
            return;
        }

        int slashIndex = currentAssetFolderRelativePath.LastIndexOf('/');
        string parentPath = slashIndex > 0
            ? currentAssetFolderRelativePath[..slashIndex]
            : AssetsRootRelativePath;
        NavigateToFolder(parentPath);
    }

    [RelayCommand]
    private void OpenAssetEntry(AssetBrowserEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        if (entry.IsFolder)
        {
            NavigateToFolder(entry.RelativePath);
            return;
        }

        if (entry.Kind == AssetEntryKind.Prefab)
        {
            InstantiatePrefab(entry);
            return;
        }

        OpenFilePath(entry.FullPath, entry.Asset?.Kind);
    }

    [RelayCommand]
    private void SetAssetViewMode(string? mode)
    {
        IsAssetGridView = !string.Equals(mode, "List", StringComparison.OrdinalIgnoreCase);
    }

    [RelayCommand]
    private void RevealSelectedAsset()
    {
        if (SelectedAssetEntry is not null)
        {
            RevealAssetPathInFinder(SelectedAssetEntry.FullPath);
            return;
        }

        RevealAssetPathInFinder(currentAssetFolderRelativePath);
    }

    [RelayCommand]
    private void CreateAssetFolder()
    {
        string? directory = CurrentAssetFolderFullPath();
        if (directory is null)
        {
            LogWarning("Cannot create folder: no project open.");
            return;
        }

        string createdPath = AssetFileTemplates.CreateUniqueFolder(directory);
        RebuildAssetBrowser();
        string relative = ToAssetRelativePath(createdPath);
        SelectedAssetEntry = CurrentFolderEntries.FirstOrDefault(
            entry => string.Equals(entry.RelativePath, relative, StringComparison.OrdinalIgnoreCase));
        LogInfo("Created folder '" + relative + "'.");
    }

    [RelayCommand]
    private void CreateNewScript()
    {
        CreateAssetFile("new_script", ".luau", AssetFileTemplates.DefaultScriptContent, openAfterCreate: true);
    }

    [RelayCommand]
    private void CreateNewMaterial()
    {
        CreateAssetFile("new_material", ".material", AssetFileTemplates.DefaultMaterialContent, openAfterCreate: false);
    }

    [RelayCommand]
    private void CreateNewShader()
    {
        CreateAssetFile("new_shader", ".shader", AssetFileTemplates.DefaultShaderContent, openAfterCreate: true);
    }

    [RelayCommand]
    private void CreateNewSpriteAnimation()
    {
        CreateAssetFile(
            "new_sprite_animation",
            ".spriteanim",
            AssetFileTemplates.DefaultSpriteAnimationContent,
            openAfterCreate: true);
    }

    [RelayCommand]
    private void CreateNewTileset()
    {
        CreateAssetFile("new_tileset", ".tileset", AssetFileTemplates.DefaultTilesetContent, openAfterCreate: true);
    }

    [RelayCommand]
    private void CreateNewPostEffect()
    {
        CreateAssetFile("new_post_effect", ".post", AssetFileTemplates.DefaultPostEffectContent, openAfterCreate: true);
    }

    [RelayCommand]
    private void CreateNewInputMap()
    {
        CreateAssetFile("input", ".inputmap", AssetFileTemplates.DefaultInputMapContent, openAfterCreate: false);
    }

    private void CreateAssetFile(string baseName, string extension, string content, bool openAfterCreate)
    {
        string? directory = CurrentAssetFolderFullPath();
        if (directory is null)
        {
            LogWarning("Cannot create asset: no project open.");
            return;
        }

        string createdPath = AssetFileTemplates.CreateUniqueFile(directory, baseName, extension, content);
        RefreshAssetDatabase(logResults: false);
        string relative = ToAssetRelativePath(createdPath);
        SelectedAssetEntry = CurrentFolderEntries.FirstOrDefault(
            entry => string.Equals(entry.RelativePath, relative, StringComparison.OrdinalIgnoreCase));
        LogInfo("Created '" + relative + "'.");

        if (openAfterCreate)
        {
            OpenFilePath(createdPath, SelectedAssetEntry?.Asset?.Kind);
        }
    }

    private string? CurrentAssetFolderFullPath()
    {
        if (!HasAssetProject || assetProjectRoot is null)
        {
            return null;
        }

        string path = Path.GetFullPath(Path.Combine(assetProjectRoot, currentAssetFolderRelativePath));
        return Directory.Exists(path) ? path : Path.Combine(assetProjectRoot, AssetsRootRelativePath);
    }

    private string ToAssetRelativePath(string fullPath)
    {
        if (assetProjectRoot is null)
        {
            return fullPath;
        }

        return NormalizeAssetRelativePath(Path.GetRelativePath(assetProjectRoot, fullPath));
    }

    private static string NormalizeAssetRelativePath(string path)
    {
        return path.Replace('\\', '/').Trim('/');
    }
}
