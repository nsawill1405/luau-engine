using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Core.Services;

internal static class AssetBrowserScanner
{
    public static AssetFolderNode BuildFolderTree(string name, string relativePath, string fullPath)
    {
        AssetFolderNode node = new(name, relativePath, fullPath);
        if (!Directory.Exists(fullPath))
        {
            return node;
        }

        IEnumerable<string> childDirectories = Directory.EnumerateDirectories(fullPath)
            .Where(path => !IsHiddenName(Path.GetFileName(path)))
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase);

        foreach (string childFullPath in childDirectories)
        {
            string childName = Path.GetFileName(childFullPath);
            string childRelative = relativePath + "/" + childName;
            node.Children.Add(BuildFolderTree(childName, childRelative, childFullPath));
        }

        return node;
    }

    public static List<AssetBrowserEntry> ListSingleFolder(
        string projectRoot,
        string folderFullPath,
        Dictionary<string, AssetItem> assetsByPath)
    {
        List<AssetBrowserEntry> entries = new();
        if (!Directory.Exists(folderFullPath))
        {
            return entries;
        }

        foreach (string directoryPath in Directory.EnumerateDirectories(folderFullPath)
            .Where(path => !IsHiddenName(Path.GetFileName(path)))
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
        {
            entries.Add(CreateFolderEntry(projectRoot, directoryPath));
        }

        foreach (string filePath in Directory.EnumerateFiles(folderFullPath)
            .Where(IsVisibleAssetFile)
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
        {
            entries.Add(CreateFileEntry(projectRoot, filePath, assetsByPath));
        }

        return entries;
    }

    public static List<AssetBrowserEntry> SearchRecursively(
        string projectRoot,
        string assetsFullPath,
        string search,
        Dictionary<string, AssetItem> assetsByPath)
    {
        List<AssetBrowserEntry> entries = new();
        if (!Directory.Exists(assetsFullPath))
        {
            return entries;
        }

        IEnumerable<string> directories = Directory.EnumerateDirectories(
                assetsFullPath,
                "*",
                SearchOption.AllDirectories)
            .Where(path => !IsHiddenPath(path, assetsFullPath))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);

        foreach (string directoryPath in directories)
        {
            string relative = ToRelativePath(projectRoot, directoryPath);
            string name = Path.GetFileName(directoryPath);
            if (name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                relative.Contains(search, StringComparison.OrdinalIgnoreCase))
            {
                entries.Add(CreateFolderEntry(projectRoot, directoryPath));
            }
        }

        IEnumerable<string> files = Directory.EnumerateFiles(
                assetsFullPath,
                "*",
                SearchOption.AllDirectories)
            .Where(path => !IsHiddenPath(path, assetsFullPath) && IsVisibleAssetFile(path))
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase);

        foreach (string filePath in files)
        {
            string relative = ToRelativePath(projectRoot, filePath);
            string name = Path.GetFileName(filePath);
            if (name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                relative.Contains(search, StringComparison.OrdinalIgnoreCase))
            {
                entries.Add(CreateFileEntry(projectRoot, filePath, assetsByPath));
            }
        }

        return entries;
    }

    public static string NormalizeRelativePath(string path)
    {
        return path.Replace('\\', '/').Trim('/');
    }

    private static AssetBrowserEntry CreateFolderEntry(string projectRoot, string directoryPath)
    {
        string name = Path.GetFileName(directoryPath);
        string relative = ToRelativePath(projectRoot, directoryPath);
        int childCount = CountVisibleChildren(directoryPath);
        string detail = childCount == 1 ? "1 item" : childCount + " items";
        return new AssetBrowserEntry(
            name,
            name,
            relative,
            directoryPath,
            isFolder: true,
            AssetEntryKind.Folder,
            "Folder",
            "DIR",
            detail);
    }

    private static AssetBrowserEntry CreateFileEntry(
        string projectRoot,
        string filePath,
        Dictionary<string, AssetItem> assetsByPath)
    {
        string fileName = Path.GetFileName(filePath);
        string relative = ToRelativePath(projectRoot, filePath);
        assetsByPath.TryGetValue(relative, out AssetItem? asset);

        AssetEntryKind kind = ResolveEntryKind(filePath, asset);
        string kindLabel = asset?.AssetType ?? KindLabelFor(kind);
        string badge = BadgeFor(filePath, kind);
        string sizeText = FormatFileSize(filePath);
        return new AssetBrowserEntry(
            fileName,
            fileName,
            relative,
            filePath,
            isFolder: false,
            kind,
            kindLabel,
            badge,
            sizeText,
            asset);
    }

    private static string ToRelativePath(string projectRoot, string fullPath)
    {
        return NormalizeRelativePath(Path.GetRelativePath(projectRoot, fullPath));
    }

    private static bool IsHiddenName(string name)
    {
        return string.IsNullOrEmpty(name) || name.StartsWith('.');
    }

    private static bool IsHiddenPath(string fullPath, string rootPath)
    {
        string relative = Path.GetRelativePath(rootPath, fullPath);
        foreach (string part in relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (IsHiddenName(part))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsVisibleAssetFile(string filePath)
    {
        string fileName = Path.GetFileName(filePath);
        if (IsHiddenName(fileName))
        {
            return false;
        }

        return !fileName.EndsWith(".meta", StringComparison.OrdinalIgnoreCase);
    }

    private static int CountVisibleChildren(string directoryPath)
    {
        if (!Directory.Exists(directoryPath))
        {
            return 0;
        }

        int dirs = Directory.EnumerateDirectories(directoryPath)
            .Count(path => !IsHiddenName(Path.GetFileName(path)));
        int files = Directory.EnumerateFiles(directoryPath)
            .Count(IsVisibleAssetFile);
        return dirs + files;
    }

    private static AssetEntryKind ResolveEntryKind(string filePath, AssetItem? asset)
    {
        if (asset is not null)
        {
            return asset.Kind switch
            {
                AssetType.Script => AssetEntryKind.Script,
                AssetType.Scene => AssetEntryKind.Scene,
                AssetType.Texture => AssetEntryKind.Texture,
                AssetType.Mesh => AssetEntryKind.Mesh,
                AssetType.Audio => AssetEntryKind.Audio,
                AssetType.Material => AssetEntryKind.Material,
                AssetType.Shader => AssetEntryKind.Shader,
                AssetType.PostEffect => AssetEntryKind.PostEffect,
                AssetType.Prefab => AssetEntryKind.Prefab,
                AssetType.InputMap => AssetEntryKind.InputMap,
                AssetType.Tileset => AssetEntryKind.Tileset,
                AssetType.SpriteAnimation => AssetEntryKind.SpriteAnimation,
                _ => AssetEntryKind.File
            };
        }

        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        return ext switch
        {
            ".luau" or ".lua" => AssetEntryKind.Script,
            ".scene" => AssetEntryKind.Scene,
            ".png" or ".jpg" or ".jpeg" => AssetEntryKind.Texture,
            ".obj" or ".fbx" or ".glb" => AssetEntryKind.Mesh,
            ".wav" or ".ogg" or ".mp3" => AssetEntryKind.Audio,
            ".material" => AssetEntryKind.Material,
            ".shader" => AssetEntryKind.Shader,
            ".post" => AssetEntryKind.PostEffect,
            ".inputmap" => AssetEntryKind.InputMap,
            ".tileset" => AssetEntryKind.Tileset,
            ".spriteanim" => AssetEntryKind.SpriteAnimation,
            _ => AssetEntryKind.File
        };
    }

    private static string KindLabelFor(AssetEntryKind kind)
    {
        return kind switch
        {
            AssetEntryKind.Folder => "Folder",
            AssetEntryKind.Script => "Luau Script",
            AssetEntryKind.Scene => "Scene",
            AssetEntryKind.Texture => "Texture",
            AssetEntryKind.Mesh => "Mesh",
            AssetEntryKind.Audio => "Audio",
            AssetEntryKind.Material => "Material",
            AssetEntryKind.Shader => "Shader",
            AssetEntryKind.PostEffect => "Post Effect",
            AssetEntryKind.Prefab => "Prefab",
            AssetEntryKind.InputMap => "Input Map",
            AssetEntryKind.Tileset => "Tileset",
            AssetEntryKind.SpriteAnimation => "Sprite Animation",
            _ => "File"
        };
    }

    private static string BadgeFor(string filePath, AssetEntryKind kind)
    {
        if (kind == AssetEntryKind.Folder)
        {
            return "DIR";
        }

        if (kind == AssetEntryKind.Prefab)
        {
            return "PREFAB";
        }

        string ext = Path.GetExtension(filePath).TrimStart('.');
        if (string.IsNullOrEmpty(ext))
        {
            return "FILE";
        }

        string upper = ext.ToUpperInvariant();
        return upper.Length > 5 ? upper[..5] : upper;
    }

    private static string FormatFileSize(string filePath)
    {
        try
        {
            long bytes = new FileInfo(filePath).Length;
            if (bytes < 1024)
            {
                return bytes + " B";
            }

            if (bytes < 1024 * 1024)
            {
                return (bytes / 1024.0).ToString("0.#") + " KB";
            }

            return (bytes / (1024.0 * 1024.0)).ToString("0.#") + " MB";
        }
        catch (IOException)
        {
            return string.Empty;
        }
    }
}
