using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private static readonly HashSet<string> ImportableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".obj", ".gltf", ".glb", ".png", ".wav", ".luau", ".material", ".shader", ".post", ".prefab"
    };

    public void ImportAssetFiles(IEnumerable<string> sourceFilePaths)
    {
        string? directory = CurrentAssetFolderFullPath();
        if (directory is null)
        {
            LogWarning("Cannot import assets: there is no asset project open.");
            return;
        }

        int imported = 0;
        foreach (string sourceFilePath in sourceFilePaths)
        {
            if (!File.Exists(sourceFilePath))
            {
                LogWarning("Skipped missing file '" + sourceFilePath + "'.");
                continue;
            }

            string extension = Path.GetExtension(sourceFilePath);
            if (!ImportableExtensions.Contains(extension))
            {
                LogWarning("Skipped unsupported file type '" + extension + "'.");
                continue;
            }

            string baseName = Path.GetFileNameWithoutExtension(sourceFilePath);
            string targetPath = UniqueImportPath(directory, baseName, extension);
            File.Copy(sourceFilePath, targetPath);
            imported++;
        }

        if (imported == 0)
        {
            return;
        }

        RefreshAssetDatabase(logResults: false);
        LogInfo("Imported " + imported + (imported == 1 ? " file." : " files."));
    }

    public void ApplyDroppedAssetToNode(SceneNode target, AssetBrowserEntry entry)
    {
        if (target.SceneObject is not SceneObject targetObject || !CanEditScene)
        {
            return;
        }

        if (entry.Kind == AssetEntryKind.Prefab)
        {
            ApplyPrefabDrop(targetObject, entry);
            return;
        }

        if (entry.Asset is null)
        {
            return;
        }

        RecordHistory("Drop " + entry.Name + " on " + targetObject.Name);
        string assetId = entry.Asset.Id.ToString();
        switch (entry.Kind)
        {
            case AssetEntryKind.Script:
                ApplyAssetDrop<ScriptComponent>(
                    targetObject,
                    component => component.ScriptAssetId = assetId,
                    () => new ScriptComponent { ScriptAssetId = assetId });
                break;
            case AssetEntryKind.Material:
                ApplyAssetDrop<MeshRendererComponent>(
                    targetObject,
                    component => component.MaterialAssetId = assetId,
                    () => new MeshRendererComponent { MeshAssetId = "builtin:cube", MaterialAssetId = assetId });
                break;
            case AssetEntryKind.Mesh:
                ApplyAssetDrop<MeshRendererComponent>(
                    targetObject,
                    component => component.MeshAssetId = assetId,
                    () => new MeshRendererComponent { MeshAssetId = assetId });
                break;
            case AssetEntryKind.Texture:
                ApplyAssetDrop<SpriteRendererComponent>(
                    targetObject,
                    component => component.SpriteAssetId = assetId,
                    () => new SpriteRendererComponent { SpriteAssetId = assetId });
                break;
            case AssetEntryKind.Audio:
                ApplyAssetDrop<AudioSourceComponent>(
                    targetObject,
                    component => component.ClipAssetId = assetId,
                    () => new AudioSourceComponent { ClipAssetId = assetId });
                break;
            default:
                LogWarning("Cannot drop a " + entry.KindLabel + " asset onto a scene object.");
                return;
        }

        RebuildComponentEditors();
        RefreshDirtyState();
        LogInfo("Applied '" + entry.Name + "' to '" + targetObject.Name + "'.");
    }

    private void ApplyPrefabDrop(SceneObject targetObject, AssetBrowserEntry entry)
    {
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

        RecordHistory("Drop Prefab " + entry.Name);
        try
        {
            PrefabUtility.InstantiateIntoDocument(Document, prefabDocument, parentId: targetObject.Id);
        }
        catch (Exception ex)
        {
            LogError("Could not instantiate prefab: " + ex.Message);
            return;
        }

        RebuildSceneNodes();
        ApplyHierarchyFilter();
        RefreshEntityCount();
        RefreshDirtyState();
        LogInfo("Instantiated prefab '" + entry.Name + "' under '" + targetObject.Name + "'.");
    }

    private static void ApplyAssetDrop<TComponent>(
        SceneObject targetObject,
        Action<TComponent> update,
        Func<TComponent> create) where TComponent : EngineComponent
    {
        TComponent? existing = targetObject.GetComponent<TComponent>();
        if (existing is not null)
        {
            update(existing);
            return;
        }

        targetObject.AddComponent(create());
    }

    private static string UniqueImportPath(string directory, string baseName, string extension)
    {
        string candidate = Path.Combine(directory, baseName + extension);
        int suffix = 1;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(directory, baseName + "_" + suffix + extension);
            suffix++;
        }

        return candidate;
    }
}
