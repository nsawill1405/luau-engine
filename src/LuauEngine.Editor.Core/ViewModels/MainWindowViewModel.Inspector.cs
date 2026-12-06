using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Assets;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

// component cards for the selected object; field edits and removals validate the whole document
// before they land, so the scene on screen is always one that can be saved
public partial class MainWindowViewModel : IComponentFieldHost
{
    private readonly ObservableCollection<ComponentEditorViewModel> selectedComponents = new();

    public ObservableCollection<ComponentEditorViewModel> SelectedComponents => selectedComponents;

    public ComponentEditorViewModel FindComponentEditor(string componentName)
    {
        return selectedComponents.First(editor => editor.Name == componentName);
    }

    [RelayCommand(CanExecute = nameof(CanRemoveComponent))]
    private void RemoveComponent(SceneComponent? sceneComponent)
    {
        if (sceneComponent is null || SelectedNode is null || !CanRemoveComponent(sceneComponent))
        {
            return;
        }

        SceneNode node = SelectedNode;
        SceneObject sceneObject = node.RequireSceneObject();
        string beforeJson = SceneSerializer.Serialize(Document);
        string? rejection = FindRemovalProblem(beforeJson, sceneObject.Id, sceneComponent.Component.GetType());
        if (rejection is not null)
        {
            LogWarning("Could not remove " + sceneComponent.Name + " from '" + node.Name + "': " + rejection);
            return;
        }

        node.RemoveComponent(sceneComponent);
        history.Record("Remove " + sceneComponent.Name, beforeJson, SelectedObjectId);
        RebuildComponentEditors();
        NotifyComponentCommands();
        RefreshDirtyState();
        LogInfo("Removed " + sceneComponent.Name + " from '" + node.Name + "'.");
    }

    private bool CanRemoveComponent(SceneComponent? sceneComponent)
    {
        if (sceneComponent is null || !CanEditScene || !CanModifySelection())
        {
            return false;
        }

        return sceneComponent.Component is not TransformComponent;
    }

    // tries the removal on a throwaway copy so a rejected removal never touches the open document
    private static string? FindRemovalProblem(string sceneJson, SceneObjectId objectId, Type componentType)
    {
        SceneDocument probe = SceneSerializer.Deserialize(sceneJson);
        SceneObject probeObject = probe.FindObject(objectId)
            ?? throw new InvalidOperationException("The selected object is missing from the scene copy.");
        EngineComponent probeComponent = probeObject.Components.First(
            component => component.GetType() == componentType);
        probeObject.RemoveComponent(probeComponent);
        try
        {
            SceneValidator.Validate(probe);
            return null;
        }
        catch (SceneSerializationException exception)
        {
            return exception.Message;
        }
    }

    partial void OnSelectedNodeChanged(SceneNode? value)
    {
        IsAddComponentPickerOpen = false;
        AddComponentFilter = string.Empty;
        RebuildComponentEditors();
        RemoveComponentCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(IsGuiElementSelected));
        OnPropertyChanged(nameof(IsTilemapSelected));
        SetSelectedGuiAnchorCommand.NotifyCanExecuteChanged();
        NotifyComponentCommands();
        NotifyHierarchyCommands();
    }

    private void RebuildComponentEditors()
    {
        selectedComponents.Clear();
        if (SelectedNode is null)
        {
            return;
        }

        foreach (SceneComponent sceneComponent in SelectedNode.Components)
        {
            // the transform gets the dedicated section above, so a card for it would be a duplicate
            if (sceneComponent.Component is TransformComponent)
            {
                continue;
            }

            List<ComponentField>? scriptFields = null;
            if (sceneComponent.Component is ScriptComponent scriptComponent)
            {
                scriptFields = BuildScriptFields(scriptComponent);
            }

            selectedComponents.Add(new ComponentEditorViewModel(SelectedNode, sceneComponent, this, scriptFields));
        }
    }

    private List<ComponentField>? BuildScriptFields(ScriptComponent scriptComponent)
    {
        string? sourceText = ResolveScriptText(scriptComponent.ScriptAssetId);
        if (sourceText is null)
        {
            return null;
        }

        IReadOnlyList<ScriptPropertyDefinition> definitions = ScriptPropertyParser.Parse(sourceText);
        if (definitions.Count == 0)
        {
            return null;
        }

        return ScriptComponentDynamicFields.BuildFields(scriptComponent, definitions);
    }

    private string? ResolveScriptText(string scriptAssetId)
    {
        if (assetDatabase is null || assetProjectRoot is null)
        {
            return null;
        }

        if (!AssetId.TryParse(scriptAssetId, out AssetId assetId) ||
            !assetDatabase.TryGetRecord(assetId, out AssetRecord record) ||
            record.Type != AssetType.Script)
        {
            return null;
        }

        string fullPath = Path.GetFullPath(Path.Combine(assetProjectRoot, record.RelativePath));
        return File.Exists(fullPath) ? File.ReadAllText(fullPath) : null;
    }

    IReadOnlyList<AssetItem> IComponentFieldHost.AssetsOfType(AssetType assetType)
    {
        return allAssets.Where(asset => asset.Kind == assetType).ToList();
    }

    void IComponentFieldHost.CommitFieldEdit(ComponentFieldViewModel fieldViewModel, object value)
    {
        ComponentField field = fieldViewModel.Field;
        string fieldName = fieldViewModel.Component.Name + " " + field.Label;
        if (!CanEditScene)
        {
            LogWarning("Could not set " + fieldName + ": the scene cannot be edited while playing.");
            return;
        }

        object previousValue = field.Read();
        if (previousValue.Equals(value))
        {
            return;
        }

        string beforeJson = SceneSerializer.Serialize(Document);
        field.Write(value);
        try
        {
            SceneValidator.Validate(Document);
        }
        catch (SceneSerializationException exception)
        {
            field.Write(previousValue);
            LogWarning("Could not set " + fieldName + ": " + exception.Message);
            return;
        }

        Guid objectId = fieldViewModel.Node.RequireSceneObject().Id.Value;
        string coalesceKey = "field:" + objectId + ":" + fieldViewModel.Component.Name + ":" + field.PropertyName;
        history.Record("Edit " + fieldName, beforeJson, SelectedObjectId, coalesceKey);
        RefreshDirtyState();
        if (fieldViewModel.Component.Component is ScriptComponent &&
            field.PropertyName == nameof(ScriptComponent.ScriptAssetId))
        {
            RebuildComponentEditors();
        }
    }

    void IComponentFieldHost.RejectFieldEdit(ComponentFieldViewModel fieldViewModel, string reason)
    {
        string fieldName = fieldViewModel.Component.Name + " " + fieldViewModel.Field.Label;
        LogWarning("Could not set " + fieldName + ": " + reason + ".");
    }
}
