using CommunityToolkit.Mvvm.Input;
using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private const string PrefabFolderName = "prefabs";

    [RelayCommand(CanExecute = nameof(CanSaveSelectedAsPrefab))]
    private void SaveSelectedAsPrefab()
    {
        if (SelectedNode?.SceneObject is not SceneObject selectedObject)
        {
            return;
        }

        if (assetProjectRoot is null)
        {
            LogWarning("Cannot save a prefab: there is no asset project open.");
            return;
        }

        SceneDocument prefabDocument;
        try
        {
            prefabDocument = PrefabUtility.ExtractSubtree(Document, selectedObject.Id);
        }
        catch (Exception ex)
        {
            LogError("Could not extract prefab: " + ex.Message);
            return;
        }

        string prefabDirectory = Path.Combine(assetProjectRoot, "assets", PrefabFolderName);
        Directory.CreateDirectory(prefabDirectory);
        string baseName = SanitizePrefabFileName(selectedObject.Name);
        string json = SceneSerializer.Serialize(prefabDocument);
        string createdPath = AssetFileTemplates.CreateUniqueFile(prefabDirectory, baseName, ".prefab", json);

        RefreshAssetDatabase(logResults: false);
        string relative = ToAssetRelativePath(createdPath);
        LogInfo("Saved prefab '" + relative + "'.");
    }

    private bool CanSaveSelectedAsPrefab()
    {
        return CanModifySelection() && CanEditScene;
    }

    [RelayCommand]
    public void InstantiatePrefab(AssetBrowserEntry? entry)
    {
        if (entry is null || entry.Kind != AssetEntryKind.Prefab)
        {
            return;
        }

        if (!File.Exists(entry.FullPath))
        {
            LogWarning("Could not instantiate prefab: '" + entry.RelativePath + "' does not exist.");
            return;
        }

        SceneDocument prefabDocument;
        try
        {
            prefabDocument = SceneSerializer.Deserialize(File.ReadAllText(entry.FullPath));
        }
        catch (Exception ex)
        {
            LogError("Could not load prefab '" + entry.RelativePath + "': " + ex.Message);
            return;
        }

        InstantiatePrefabDocument(prefabDocument, entry.Name);
    }

    public void InstantiatePrefabAsset(string assetPathOrId)
    {
        if (assetProjectRoot is null)
        {
            LogWarning("Could not instantiate prefab: there is no asset project open.");
            return;
        }

        string? relativePath = null;
        if (assetPathOrId.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
        {
            relativePath = assetPathOrId;
        }
        else if (AssetId.TryParse(assetPathOrId, out AssetId assetId) &&
                 assetDatabase is not null &&
                 assetDatabase.TryGetRecord(assetId, out AssetRecord record) &&
                 record.Type == AssetType.Prefab)
        {
            relativePath = record.RelativePath;
        }

        if (relativePath is null)
        {
            LogWarning("Could not instantiate prefab: '" + assetPathOrId + "' is not a prefab asset.");
            return;
        }

        string fullPath = Path.GetFullPath(Path.Combine(assetProjectRoot, relativePath));
        if (!File.Exists(fullPath))
        {
            LogWarning("Could not instantiate prefab: '" + relativePath + "' does not exist.");
            return;
        }

        SceneDocument prefabDocument;
        try
        {
            prefabDocument = SceneSerializer.Deserialize(File.ReadAllText(fullPath));
        }
        catch (Exception ex)
        {
            LogError("Could not load prefab '" + relativePath + "': " + ex.Message);
            return;
        }

        string displayName = Path.GetFileNameWithoutExtension(relativePath);
        InstantiatePrefabDocument(prefabDocument, displayName);
    }

    private void InstantiatePrefabDocument(SceneDocument prefabDocument, string displayName)
    {
        if (!CanEditScene)
        {
            LogWarning("Cannot instantiate a prefab while playing.");
            return;
        }

        RecordHistory("Instantiate Prefab " + displayName);
        SceneObjectId newRootId;
        try
        {
            newRootId = PrefabUtility.InstantiateIntoDocument(Document, prefabDocument);
        }
        catch (Exception ex)
        {
            LogError("Could not instantiate prefab: " + ex.Message);
            return;
        }

        RebuildSceneNodes();
        SelectedNode = FindNodeByObjectId(RootNodes[0], newRootId.Value);
        ApplyHierarchyFilter();
        RefreshEntityCount();
        RefreshDirtyState();
        LogInfo("Instantiated prefab '" + displayName + "'.");
    }

    private static string SanitizePrefabFileName(string name)
    {
        var chars = new List<char>(name.Length);
        foreach (char c in name)
        {
            bool valid = char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_';
            chars.Add(valid ? c : '_');
        }

        string sanitized = new string(chars.ToArray()).Trim();
        return sanitized.Length == 0 ? "prefab" : sanitized;
    }
}
