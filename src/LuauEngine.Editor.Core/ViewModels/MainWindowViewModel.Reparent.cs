using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.ViewModels;

// moving an object keeps its local transform values as they are, so it may jump in world space
// when the new parent sits somewhere else. sibling order is the order of objects in the document,
// which the outliner, the saved file and the runtime world (entity ids follow document order) all share
public partial class MainWindowViewModel
{
    // a null parent or the scene root makes the node top level; the node becomes the new parent's last child.
    // returns false when nothing moved
    public bool ReparentNode(SceneNode node, SceneNode? newParent)
    {
        ArgumentNullException.ThrowIfNull(node);

        SceneNode targetParent = newParent ?? RootNodes[0];
        int lastIndex = targetParent.Children.Count(child => !ReferenceEquals(child, node));
        return MoveNode(node, targetParent, lastIndex);
    }

    // index is the node's position among the new parent's children once it has moved, so it runs from 0
    // to the number of those children not counting the node itself. returns false when nothing moved
    public bool MoveNode(SceneNode node, SceneNode? newParent, int index)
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
        if (currentParent is null)
        {
            return false;
        }

        List<SceneNode> otherSiblings = targetParent.Children.Where(child => !ReferenceEquals(child, node)).ToList();
        if (index < 0 || index > otherSiblings.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                index,
                "The index must be between 0 and " + otherSiblings.Count + ".");
        }

        bool sameParent = ReferenceEquals(currentParent, targetParent);
        int currentIndex = currentParent.Children.IndexOf(node);
        if (sameParent && currentIndex == index)
        {
            return false;
        }

        RecordHistory((sameParent ? "Reorder " : "Reparent ") + node.Name);
        MoveInDocument(node.RequireSceneObject(), targetParent, otherSiblings, index, sameParent);
        if (sameParent)
        {
            currentParent.Children.Move(currentIndex, index);
        }
        else
        {
            currentParent.Children.Remove(node);
            targetParent.Children.Insert(index, node);
        }

        SelectedNode = node;
        NotifyHierarchyCommands();
        RefreshDirtyState();
        LogMove(node, targetParent, sameParent);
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

    // siblings are kept in document order, so placing the object next to its new neighbour sets its position
    private void MoveInDocument(
        SceneObject sceneObject,
        SceneNode targetParent,
        List<SceneNode> otherSiblings,
        int index,
        bool sameParent)
    {
        if (!sameParent)
        {
            SceneObjectId? parentId = targetParent.SceneObject?.Id;
            Document.Reparent(sceneObject.Id, parentId);
        }

        if (index < otherSiblings.Count)
        {
            SceneObject nextSibling = otherSiblings[index].RequireSceneObject();
            Document.MoveBefore(sceneObject.Id, nextSibling.Id);
            return;
        }

        if (otherSiblings.Count > 0)
        {
            SceneObject previousSibling = otherSiblings[^1].RequireSceneObject();
            Document.MoveAfter(sceneObject.Id, previousSibling.Id);
        }
    }

    private void LogMove(SceneNode node, SceneNode targetParent, bool sameParent)
    {
        if (sameParent)
        {
            LogInfo("Reordered '" + node.Name + "' under '" + targetParent.Name + "'.");
            return;
        }

        LogInfo("Moved '" + node.Name + "' under '" + targetParent.Name + "'.");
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
