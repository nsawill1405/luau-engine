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

        SceneObject sceneObject = Document.CreateObject(SceneNodeKinds.DefaultName(kind), parentId);
        sceneObject.AddComponent(new TransformComponent());
        EngineComponent? kindComponent = SceneNodeKinds.CreateKindComponent(kind);
        if (kindComponent is not null)
        {
            sceneObject.AddComponent(kindComponent);
        }

        SceneNode node = SceneNodeTreeBuilder.BuildSubtree(Document, sceneObject, OnSceneNodeEdited);
        parent.Children.Add(node);
        SelectedNode = node;
        RefreshEntityCount();
        IsDirty = true;
        LogInfo("Added " + node.KindText + " '" + node.Name + "'.");
    }

    [RelayCommand(CanExecute = nameof(CanModifySelection))]
    private void DeleteSelection()
    {
        if (SelectedNode is null)
        {
            return;
        }

        SceneNode node = SelectedNode;
        SceneNode? parent = FindParent(RootNodes[0], node);
        if (parent is null)
        {
            return;
        }

        Document.RemoveObject(node.RequireSceneObject().Id);
        parent.Children.Remove(node);
        SelectedNode = parent;
        RefreshEntityCount();
        IsDirty = true;
        LogInfo("Deleted '" + node.Name + "'.");
    }

    [RelayCommand(CanExecute = nameof(CanModifySelection))]
    private void DuplicateSelection()
    {
        if (SelectedNode is null)
        {
            return;
        }

        SceneNode source = SelectedNode;
        SceneNode? parent = FindParent(RootNodes[0], source);
        if (parent is null)
        {
            return;
        }

        string cloneName = MakeUniqueName(parent.Children, source.Name + " Copy");
        SceneObject sourceObject = source.RequireSceneObject();
        SceneObject cloneObject = SceneObjectDuplicator.DuplicateSubtree(Document, sourceObject, cloneName);
        SceneNode clone = SceneNodeTreeBuilder.BuildSubtree(Document, cloneObject, OnSceneNodeEdited);
        int insertIndex = parent.Children.IndexOf(source) + 1;
        parent.Children.Insert(insertIndex, clone);
        SelectedNode = clone;
        RefreshEntityCount();
        IsDirty = true;
        LogInfo("Duplicated '" + source.Name + "'.");
    }

    [RelayCommand(CanExecute = nameof(CanAddScriptComponent))]
    private void AddScriptComponent()
    {
        if (SelectedNode is null)
        {
            return;
        }

        SelectedNode.AddComponent(new ScriptComponent());
        AddScriptComponentCommand.NotifyCanExecuteChanged();
        IsDirty = true;
        LogInfo("Added Luau Script component to '" + SelectedNode.Name + "'.");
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
        SceneNode root = SceneNodeTreeBuilder.BuildRoot(Document, OnSceneNodeEdited);
        RootNodes.Clear();
        RootNodes.Add(root);
        SelectedNode = root;
        RefreshEntityCount();
    }

    private void OnSceneNodeEdited(object? sender, EventArgs e)
    {
        IsDirty = true;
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
