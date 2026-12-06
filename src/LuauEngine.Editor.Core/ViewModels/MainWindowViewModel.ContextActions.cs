using System.Reflection;
using System.Text;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

// right-click context menu actions shared by the explorer, viewport, inspector, and asset browser
public partial class MainWindowViewModel
{
    [RelayCommand]
    private void ResetSelectedTransform()
    {
        if (!CanResetSelectionTransform())
        {
            return;
        }

        ResetSelectedTransformCore("Reset Transform", resetPosition: true, resetRotation: true, resetScale: true);
    }

    [RelayCommand]
    private void ResetSelectedPosition()
    {
        if (!CanResetSelectionTransform())
        {
            return;
        }

        ResetSelectedTransformCore("Reset Position", resetPosition: true, resetRotation: false, resetScale: false);
    }

    [RelayCommand]
    private void ResetSelectedRotation()
    {
        if (!CanResetSelectionTransform())
        {
            return;
        }

        ResetSelectedTransformCore("Reset Rotation", resetPosition: false, resetRotation: true, resetScale: false);
    }

    [RelayCommand]
    private void ResetSelectedScale()
    {
        if (!CanResetSelectionTransform())
        {
            return;
        }

        ResetSelectedTransformCore("Reset Scale", resetPosition: false, resetRotation: false, resetScale: true);
    }

    private bool CanResetSelectionTransform()
    {
        return CanEditScene
            && SelectedNode is not null
            && !SelectedNode.IsSceneRoot
            && SelectedNode.SceneObject is not null;
    }

    private void ResetSelectedTransformCore(string label, bool resetPosition, bool resetRotation, bool resetScale)
    {
        SceneNode node = SelectedNode!;
        SceneObject sceneObject = node.RequireSceneObject();
        TransformComponent? transform = sceneObject.Components.OfType<TransformComponent>().FirstOrDefault();
        if (transform is null)
        {
            return;
        }

        string beforeJson = SceneSerializer.Serialize(Document);
        if (resetPosition)
        {
            transform.Position = Vector3.Zero;
        }

        if (resetRotation)
        {
            transform.RotationDegrees = Vector3.Zero;
        }

        if (resetScale)
        {
            transform.Scale = Vector3.One;
        }

        history.Record(label, beforeJson, SelectedObjectId);
        RebuildComponentEditors();
        NotifyComponentCommands();
        RefreshDirtyState();
        node.Transform.NotifyAxesChanged();
        LogInfo(label + " applied to '" + node.Name + "'.");
    }

    [RelayCommand]
    private void ResetComponent(SceneComponent? sceneComponent)
    {
        if (sceneComponent is null || SelectedNode is null || !CanEditScene || !CanModifySelection())
        {
            return;
        }

        SceneNode node = SelectedNode;
        SceneObject sceneObject = node.RequireSceneObject();
        Type componentType = sceneComponent.Component.GetType();
        EngineComponent? freshComponent = TryCreateComponentInstance(componentType);
        if (freshComponent is null)
        {
            LogWarning("Cannot reset " + sceneComponent.Name + ": the component type cannot be recreated.");
            return;
        }

        string beforeJson = SceneSerializer.Serialize(Document);
        sceneObject.RemoveComponent(sceneComponent.Component);
        sceneObject.AddComponent(freshComponent);
        history.Record("Reset " + sceneComponent.Name, beforeJson, SelectedObjectId);
        RebuildComponentEditors();
        NotifyComponentCommands();
        RefreshDirtyState();
        LogInfo("Reset " + sceneComponent.Name + " on '" + node.Name + "' to defaults.");
    }

    private static EngineComponent? TryCreateComponentInstance(Type componentType)
    {
        try
        {
            return Activator.CreateInstance(componentType) as EngineComponent;
        }
        catch (MissingMethodException)
        {
            return null;
        }
        catch (TargetInvocationException)
        {
            return null;
        }
    }

    [RelayCommand]
    private void AttachAssetToSelected(AssetBrowserEntry? entry)
    {
        if (entry is null || entry.IsFolder || SelectedNode is null)
        {
            return;
        }

        ApplyDroppedAssetToNode(SelectedNode, entry);
    }

    [RelayCommand]
    private void DuplicateAssetEntry(AssetBrowserEntry? entry)
    {
        if (entry is null || entry.IsFolder || !HasAssetProject)
        {
            return;
        }

        if (!IsPathInsideAssetsRoot(entry.FullPath))
        {
            LogWarning("Cannot duplicate '" + entry.RelativePath + "': the file is outside the assets folder.");
            return;
        }

        if (!File.Exists(entry.FullPath))
        {
            LogWarning("Cannot duplicate '" + entry.RelativePath + "': the file no longer exists.");
            return;
        }

        string directory = Path.GetDirectoryName(entry.FullPath) ?? string.Empty;
        string stem = Path.GetFileNameWithoutExtension(entry.FullPath);
        string extension = Path.GetExtension(entry.FullPath);
        string candidatePath = Path.Combine(directory, stem + "_copy" + extension);
        int suffix = 2;
        while (File.Exists(candidatePath))
        {
            candidatePath = Path.Combine(directory, stem + "_copy_" + suffix + extension);
            suffix++;
        }

        File.Copy(entry.FullPath, candidatePath);
        foreach (string sidecarPath in AssetSidecarPaths(entry.FullPath))
        {
            if (File.Exists(sidecarPath))
            {
                string sidecarCopy = candidatePath + sidecarPath[entry.FullPath.Length..];
                File.Copy(sidecarPath, sidecarCopy);
            }
        }

        RefreshAssets();
        LogInfo("Duplicated '" + entry.RelativePath + "' as '" + Path.GetFileName(candidatePath) + "'.");
    }

    private static IEnumerable<string> AssetSidecarPaths(string fullPath)
    {
        yield return fullPath + ".meta";
    }

    [RelayCommand]
    private void DeleteAssetEntry(AssetBrowserEntry? entry)
    {
        if (entry is null || entry.IsFolder || !HasAssetProject)
        {
            return;
        }

        if (!IsPathInsideAssetsRoot(entry.FullPath))
        {
            LogWarning("Refusing to delete '" + entry.RelativePath + "': the path is outside the assets folder.");
            return;
        }

        if (!File.Exists(entry.FullPath))
        {
            LogWarning("Cannot delete '" + entry.RelativePath + "': the file no longer exists.");
            return;
        }

        File.Delete(entry.FullPath);
        string metaPath = entry.FullPath + ".meta";
        if (File.Exists(metaPath))
        {
            File.Delete(metaPath);
        }

        if (SelectedAssetEntry is not null
            && string.Equals(SelectedAssetEntry.FullPath, entry.FullPath, StringComparison.Ordinal))
        {
            SelectedAssetEntry = null;
        }

        RefreshAssets();
        LogInfo("Deleted '" + entry.RelativePath + "'.");
    }

    private bool IsPathInsideAssetsRoot(string fullPath)
    {
        if (assetProjectRoot is null)
        {
            return false;
        }

        string assetsRoot = Path.GetFullPath(Path.Combine(assetProjectRoot, AssetsRootRelativePath));
        string canonical = Path.GetFullPath(fullPath);
        string rootWithSeparator = assetsRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return canonical.StartsWith(rootWithSeparator, StringComparison.Ordinal)
            && !string.Equals(canonical, assetsRoot.TrimEnd(Path.DirectorySeparatorChar), StringComparison.Ordinal);
    }

    public string GetAssetIdText(AssetBrowserEntry? entry)
    {
        if (entry is null)
        {
            return string.Empty;
        }

        if (entry.Asset is not null)
        {
            return entry.Asset.Id.ToString();
        }

        return entry.RelativePath;
    }

    public string GetAllConsoleText()
    {
        StringBuilder builder = new();
        foreach (EditorConsoleEntry entry in ConsoleEntries)
        {
            builder.Append('[').Append(entry.Timestamp.ToString("HH:mm:ss")).Append("] ");
            builder.Append(entry.Message);
            builder.AppendLine();
        }

        return builder.ToString();
    }
}
