using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

public partial class MainWindowViewModel
{
    [RelayCommand]
    private void AddNode(string kindText)
    {
        SceneNode parent = SelectedNode ?? RootNodes[0];
        SceneObjectId? parentId = parent.SceneObject?.Id;
        SceneNodeKind kind = SceneNodeKinds.Parse(kindText);
        RecordHistory("Add " + SceneNodeKinds.DisplayText(kind));

        SceneObject sceneObject = Document.CreateObject(SceneNodeKinds.DefaultName(kind), parentId);
        sceneObject.AddComponent(new TransformComponent());
        EngineComponent? kindComponent = SceneNodeKinds.CreateKindComponent(kind);
        if (kindComponent is not null)
        {
            sceneObject.AddComponent(kindComponent);
        }

        SceneNode node = BuildNodeSubtree(sceneObject);
        parent.Children.Add(node);
        SelectedNode = node;
        ApplyHierarchyFilter();
        RefreshEntityCount();
        RefreshDirtyState();
        LogInfo("Added " + node.KindText + " '" + node.Name + "'.");
    }

    [RelayCommand(CanExecute = nameof(CanModifySelection))]
    private void DeleteSelection()
    {
        // capture first: the selection changes as objects come out of the tree
        System.Collections.Generic.List<SceneNode> nodes = AllSelectedNodes().ToList();
        if (nodes.Count == 0)
        {
            return;
        }

        RecordHistory(nodes.Count == 1 ? "Delete " + nodes[0].Name : "Delete " + nodes.Count + " objects");
        SceneNode? fallbackParent = null;
        foreach (SceneNode node in nodes)
        {
            SceneNode? parent = FindParent(RootNodes[0], node);
            if (parent is null)
            {
                continue;
            }

            fallbackParent ??= parent;
            Document.RemoveObject(node.RequireSceneObject().Id);
            parent.Children.Remove(node);
        }

        AdditionalSelection.Clear();
        SelectedNode = fallbackParent ?? RootNodes[0];
        RefreshEntityCount();
        RefreshDirtyState();
        LogInfo(nodes.Count == 1 ? "Deleted '" + nodes[0].Name + "'." : "Deleted " + nodes.Count + " objects.");
    }

    [RelayCommand(CanExecute = nameof(CanModifySelection))]
    private void DuplicateSelection()
    {
        System.Collections.Generic.List<SceneNode> sources = AllSelectedNodes().ToList();
        if (sources.Count == 0)
        {
            return;
        }

        RecordHistory(sources.Count == 1 ? "Duplicate " + sources[0].Name : "Duplicate " + sources.Count + " objects");
        SceneNode? lastClone = null;
        foreach (SceneNode source in sources)
        {
            SceneNode? parent = FindParent(RootNodes[0], source);
            if (parent is null)
            {
                continue;
            }

            string cloneName = MakeUniqueName(parent.Children, source.Name + " Copy");
            SceneObject sourceObject = source.RequireSceneObject();
            SceneObject cloneObject = SceneObjectDuplicator.DuplicateSubtree(Document, sourceObject, cloneName);
            SceneNode clone = BuildNodeSubtree(cloneObject);
            int insertIndex = parent.Children.IndexOf(source) + 1;
            parent.Children.Insert(insertIndex, clone);
            lastClone = clone;
        }

        AdditionalSelection.Clear();
        if (lastClone is not null)
        {
            SelectedNode = lastClone;
        }

        RefreshEntityCount();
        RefreshDirtyState();
        string message = sources.Count == 1
            ? "Duplicated '" + sources[0].Name + "'."
            : "Duplicated " + sources.Count + " objects.";
        LogInfo(message);
    }

    [RelayCommand(CanExecute = nameof(CanAddScriptComponent))]
    private void AddScriptComponent()
    {
        if (SelectedNode is null)
        {
            return;
        }

        RecordHistory("Add Script");
        SelectedNode.AddComponent(new ScriptComponent());
        RebuildComponentEditors();
        NotifyComponentCommands();
        RefreshDirtyState();
        LogInfo("Added Luau Script component to '" + SelectedNode.Name + "'.");
    }

    [RelayCommand(CanExecute = nameof(CanAddPostProcessingComponent))]
    private void AddPostProcessingComponent()
    {
        if (SelectedNode is null)
        {
            return;
        }

        RecordHistory("Add Post Processing");
        SelectedNode.AddComponent(new PostProcessingComponent());
        RebuildComponentEditors();
        NotifyComponentCommands();
        RefreshDirtyState();
        LogInfo("Added Post Processing component to '" + SelectedNode.Name + "'.");
    }

    private bool CanAddPostProcessingComponent()
    {
        if (!CanModifySelection())
        {
            return false;
        }

        // post effects read the camera, so the component only makes sense beside one
        bool hasCamera = SelectedNode!.HasComponent<CameraComponent>();
        bool hasPostProcessing = SelectedNode!.HasComponent<PostProcessingComponent>();
        return hasCamera && !hasPostProcessing;
    }

    private bool CanModifySelection()
    {
        return SelectedNode is not null && !SelectedNode.IsSceneRoot;
    }

    private bool CanAddScriptComponent()
    {
        if (!CanModifySelection())
        {
            return false;
        }

        bool hasScript = SelectedNode!.HasComponent<ScriptComponent>();
        return !hasScript;
    }

    private void RebuildSceneNodes()
    {
        SceneNode root = SceneNodeTreeBuilder.BuildRoot(Document, OnSceneNodeEditing, OnSceneNodeEdited);
        RootNodes.Clear();
        RootNodes.Add(root);
        SelectedNode = root;
        ApplyHierarchyFilter();
        RefreshEntityCount();
    }

    private SceneNode BuildNodeSubtree(SceneObject sceneObject)
    {
        return SceneNodeTreeBuilder.BuildSubtree(Document, sceneObject, OnSceneNodeEditing, OnSceneNodeEdited);
    }

    private void OnSceneNodeEditing(object? sender, SceneNodeEditingEventArgs e)
    {
        if (sender is not SceneNode node)
        {
            throw new InvalidOperationException("Scene node edits must come from a SceneNode.");
        }

        Guid objectId = node.RequireSceneObject().Id.Value;
        if (e.Kind == SceneNodeEditKind.Rename)
        {
            RecordHistory("Rename " + node.Name, "rename:" + objectId);
            return;
        }

        string keySuffix = isApplyingViewportDrag ? ":drag" : ":" + e.PropertyName;
        RecordHistory("Edit Transform", "transform:" + objectId + keySuffix);
    }

    private void OnSceneNodeEdited(object? sender, EventArgs e)
    {
        ApplyHierarchyFilter();
        RefreshDirtyState();
    }

    private static string MakeUniqueName(IEnumerable<SceneNode> siblings, string baseName)
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        foreach (SceneNode sibling in siblings)
        {
            names.Add(sibling.Name);
        }

        if (!names.Contains(baseName))
        {
            return baseName;
        }

        int suffix = 2;
        while (names.Contains(baseName + " " + suffix))
        {
            suffix += 1;
        }

        return baseName + " " + suffix;
    }

    private static SceneNode? FindParent(SceneNode root, SceneNode target)
    {
        foreach (SceneNode child in root.Children)
        {
            if (ReferenceEquals(child, target))
            {
                return root;
            }

            SceneNode? parent = FindParent(child, target);
            if (parent is not null)
            {
                return parent;
            }
        }

        return null;
    }

    private void RefreshEntityCount()
    {
        EntityCount = Document.Objects.Count;
    }
}
