using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

// moving an object keeps its local transform values as they are, so it may jump in world space
// when the new parent sits somewhere else; the moved object becomes the new parent's last child
public partial class MainWindowViewModel
{
    // a null parent or the scene root makes the node top level; returns false when nothing moved
    public bool ReparentNode(SceneNode node, SceneNode? newParent)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (!CanEditScene)
        {
            LogWarning("Could not move '" + node.Name + "': the scene cannot be edited while playing.");
            return false;
        }

        if (node.IsSceneRoot)
        {
            return false;
        }

        SceneNode root = RootNodes[0];
        SceneNode targetParent = newParent ?? root;
        bool isSelfOrDescendant = ReferenceEquals(targetParent, node) || IsDescendantOf(targetParent, node);
        if (isSelfOrDescendant)
        {
            LogWarning("Could not move '" + node.Name + "' under itself or one of its children.");
            return false;
        }

        SceneNode? currentParent = FindParent(root, node);
        if (currentParent is null || ReferenceEquals(currentParent, targetParent))
        {
            return false;
        }

        RecordHistory("Reparent " + node.Name);
        SceneObject sceneObject = node.RequireSceneObject();
        SceneObjectId? parentId = targetParent.SceneObject?.Id;
        SceneObject? lastSibling = Document.GetChildren(parentId).LastOrDefault();
        Document.Reparent(sceneObject.Id, parentId);
        if (lastSibling is not null)
        {
            Document.MoveAfter(sceneObject.Id, lastSibling.Id);
        }

        currentParent.Children.Remove(node);
        targetParent.Children.Add(node);
        SelectedNode = node;
        UnparentSelectionCommand.NotifyCanExecuteChanged();
        RefreshDirtyState();
        LogInfo("Moved '" + node.Name + "' under '" + targetParent.Name + "'.");
        return true;
    }

    public SceneNode? FindSceneNode(Guid objectId)
    {
        return FindDescendant(RootNodes[0], objectId);
    }

    [RelayCommand(CanExecute = nameof(CanUnparentSelection))]
    private void UnparentSelection()
    {
        if (SelectedNode is null)
        {
            return;
        }

        ReparentNode(SelectedNode, null);
    }

    private bool CanUnparentSelection()
    {
        if (!CanEditScene || !CanModifySelection())
        {
            return false;
        }

        SceneNode? parent = FindParent(RootNodes[0], SelectedNode!);
        return parent is not null && !parent.IsSceneRoot;
    }

    private static bool IsDescendantOf(SceneNode candidate, SceneNode ancestor)
    {
        foreach (SceneNode child in ancestor.Children)
        {
            if (ReferenceEquals(child, candidate) || IsDescendantOf(candidate, child))
            {
                return true;
            }
        }

        return false;
    }
}
