using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace LuauEngine.Editor.Core.Models;

public enum AssetEntryKind
{
    Folder,
    Script,
    Scene,
    Texture,
    Mesh,
    Audio,
    Material,
    Shader,
    PostEffect,
    Prefab,
    InputMap,
    Tileset,
    SpriteAnimation,
    File
}

public sealed partial class AssetFolderNode : ObservableObject
{
    [ObservableProperty]
    private bool isExpanded = true;

    public AssetFolderNode(string name, string relativePath, string fullPath)
    {
        Name = name;
        RelativePath = relativePath;
        FullPath = fullPath;
        Children = new ObservableCollection<AssetFolderNode>();
    }

    public string Name { get; }

    public string RelativePath { get; }

    public string FullPath { get; }

    public ObservableCollection<AssetFolderNode> Children { get; }
}

public sealed class AssetBrowserEntry
{
    public AssetBrowserEntry(
        string name,
        string displayName,
        string relativePath,
        string fullPath,
        bool isFolder,
        AssetEntryKind kind,
        string kindLabel,
        string badgeText,
        string detailText,
        AssetItem? asset = null)
    {
        Name = name;
        DisplayName = displayName;
        RelativePath = relativePath;
        FullPath = fullPath;
        IsFolder = isFolder;
        Kind = kind;
        KindLabel = kindLabel;
        BadgeText = badgeText;
        DetailText = detailText;
        Asset = asset;
    }

    public string Name { get; }

    public string DisplayName { get; }

    public string RelativePath { get; }

    public string FullPath { get; }

    public bool IsFolder { get; }

    public AssetEntryKind Kind { get; }

    public string KindLabel { get; }

    public string BadgeText { get; }

    public string DetailText { get; }

    public AssetItem? Asset { get; }
}

public sealed record AssetBreadcrumbSegment(string Name, string RelativePath, bool IsLast);
