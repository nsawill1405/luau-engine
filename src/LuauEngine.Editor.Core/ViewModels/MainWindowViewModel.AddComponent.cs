using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    private readonly ObservableCollection<AddableComponentOption> filteredAddableComponents = new();
    private string addComponentFilter = string.Empty;

    [ObservableProperty]
    private bool isAddComponentPickerOpen;

    public ObservableCollection<AddableComponentOption> FilteredAddableComponents => filteredAddableComponents;

    public bool CanOpenAddComponentPicker => CanEditScene && CanModifySelection();

    public string AddComponentFilter
    {
        get => addComponentFilter;
        set
        {
            if (SetProperty(ref addComponentFilter, value))
            {
                RefreshAddableComponents();
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanToggleAddComponentPicker))]
    private void ToggleAddComponentPicker()
    {
        IsAddComponentPickerOpen = !IsAddComponentPickerOpen;
        if (IsAddComponentPickerOpen)
        {
            AddComponentFilter = string.Empty;
            RefreshAddableComponents();
        }
    }

    [RelayCommand]
    private void CloseAddComponentPicker()
    {
        IsAddComponentPickerOpen = false;
        AddComponentFilter = string.Empty;
    }

    [RelayCommand(CanExecute = nameof(CanExecuteAddComponent))]
    private void AddComponent(AddableComponentOption? option)
    {
        if (option is null)
        {
            return;
        }

        TryAttachComponentDescriptor(option.Descriptor);
    }

    public bool AddComponentById(string componentId)
    {
        ComponentDescriptor? descriptor = ComponentCatalog.FindById(componentId);
        if (descriptor is null)
        {
            LogWarning("Unknown component '" + componentId + "'.");
            return false;
        }

        return TryAttachComponentDescriptor(descriptor);
    }

    private bool CanToggleAddComponentPicker()
    {
        return CanEditScene && CanModifySelection();
    }

    private bool CanExecuteAddComponent(AddableComponentOption? option)
    {
        return option is not null && option.IsAvailable && CanEditScene && CanModifySelection();
    }

    private bool TryAttachComponentDescriptor(ComponentDescriptor descriptor)
    {
        if (!CanEditScene || !CanModifySelection() || SelectedNode is null)
        {
            return false;
        }

        SceneNode node = SelectedNode;
        SceneObject target = node.RequireSceneObject();
        string beforeJson = SceneSerializer.Serialize(Document);
        List<EngineComponent> toAttach = ComponentCatalog.CreateComponentsToAttach(descriptor, target);
        string? rejection = FindAdditionProblem(beforeJson, target.Id, toAttach);
        if (rejection is not null)
        {
            LogWarning("Could not add " + descriptor.Name + " to '" + node.Name + "': " + rejection);
            return false;
        }

        foreach (EngineComponent component in toAttach)
        {
            node.AddComponent(component);
        }

        history.Record("Add " + descriptor.Name, beforeJson, SelectedObjectId);
        IsAddComponentPickerOpen = false;
        AddComponentFilter = string.Empty;
        RebuildComponentEditors();
        NotifyComponentCommands();
        RefreshDirtyState();

        if (toAttach.Count > 1)
        {
            string companionName = SceneComponent.Describe(toAttach[0]).Name;
            LogInfo("Added " + descriptor.Name + " (with " + companionName + ") to '" + node.Name + "'.");
        }
        else
        {
            LogInfo("Added " + descriptor.Name + " to '" + node.Name + "'.");
        }

        return true;
    }

    private static string? FindAdditionProblem(
        string sceneJson,
        SceneObjectId objectId,
        IReadOnlyList<EngineComponent> componentsToAttach)
    {
        SceneDocument probe = SceneSerializer.Deserialize(sceneJson);
        SceneObject probeObject = probe.FindObject(objectId)
            ?? throw new InvalidOperationException("The selected object is missing from the scene copy.");

        foreach (EngineComponent component in componentsToAttach)
        {
            probeObject.AddComponent(component.Clone());
        }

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

    private void RefreshAddableComponents()
    {
        filteredAddableComponents.Clear();
        if (SelectedNode is null || SelectedNode.IsSceneRoot)
        {
            return;
        }

        SceneObject target = SelectedNode.RequireSceneObject();
        string query = AddComponentFilter.Trim();
        foreach (ComponentDescriptor descriptor in ComponentCatalog.All)
        {
            bool matchesQuery = string.IsNullOrEmpty(query) ||
                descriptor.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                descriptor.Category.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                descriptor.Description.Contains(query, StringComparison.OrdinalIgnoreCase);
            if (!matchesQuery)
            {
                continue;
            }

            AddableComponentOption option = ComponentCatalog.EvaluateOption(descriptor, target, Document);
            filteredAddableComponents.Add(option);
        }
    }

    private void NotifyComponentCommands()
    {
        AddScriptComponentCommand.NotifyCanExecuteChanged();
        AddPostProcessingComponentCommand.NotifyCanExecuteChanged();
        ToggleAddComponentPickerCommand.NotifyCanExecuteChanged();
        AddComponentCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanOpenAddComponentPicker));
        RefreshAddableComponents();
    }
}
