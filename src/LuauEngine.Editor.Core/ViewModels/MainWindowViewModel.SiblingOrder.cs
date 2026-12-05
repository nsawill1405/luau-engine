using CommunityToolkit.Mvvm.Input;
using LuauEngine.Editor.Core.Models;

namespace LuauEngine.Editor.Core.ViewModels;

// outliner drops and the Move Up / Move Down commands, all built on MoveNode
public partial class MainWindowViewModel
{
    // false for drops onto the dragged node itself or anything inside it, which would make a cycle
    public bool CanDropNode(SceneNode node, SceneNode target)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(target);

        if (!CanEditScene || node.IsSceneRoot || ReferenceEquals(node, target))
        {
            return false;
        }

        return !IsDescendantOf(target, node);
    }

    // dropping on "Main Scene" always makes the node a top-level last child, whatever the zone
    public bool DropNode(SceneNode node, SceneNode target, OutlinerDropZone zone)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(target);

        if (ReferenceEquals(node, target))
        {
            return false;
        }

        if (zone == OutlinerDropZone.Into || target.IsSceneRoot)
        {
            return ReparentNode(node, target);
        }

        SceneNode? targetParent = FindParent(RootNodes[0], target);
        if (targetParent is null)
        {
            return false;
        }

        List<SceneNode> otherSiblings = targetParent.Children.Where(child => !ReferenceEquals(child, node)).ToList();
        int targetIndex = otherSiblings.IndexOf(target);
        int index = zone == OutlinerDropZone.After ? targetIndex + 1 : targetIndex;
        return MoveNode(node, targetParent, index);
    }

    [RelayCommand(CanExecute = nameof(CanMoveSelectionUp))]
    private void MoveSelectionUp()
    {
        MoveSelectionBy(-1);
    }

    [RelayCommand(CanExecute = nameof(CanMoveSelectionDown))]
    private void MoveSelectionDown()
    {
        MoveSelectionBy(1);
    }

    private bool CanMoveSelectionUp()
    {
        return CanMoveSelectionBy(-1);
    }

    private bool CanMoveSelectionDown()
    {
        return CanMoveSelectionBy(1);
    }

    private bool CanMoveSelectionBy(int offset)
    {
        if (!CanEditScene || !CanModifySelection())
        {
            return false;
        }

        SceneNode node = SelectedNode!;
        SceneNode? parent = FindParent(RootNodes[0], node);
        if (parent is null)
        {
            return false;
        }

        int newIndex = parent.Children.IndexOf(node) + offset;
        return newIndex >= 0 && newIndex < parent.Children.Count;
    }

    private void MoveSelectionBy(int offset)
    {
        if (!CanMoveSelectionBy(offset))
        {
            return;
        }

        SceneNode node = SelectedNode!;
        SceneNode parent = FindParent(RootNodes[0], node)!;
        int newIndex = parent.Children.IndexOf(node) + offset;
        MoveNode(node, parent, newIndex);
    }

    // sibling counts and positions change without the selection changing, so these are refreshed by hand
    private void NotifyHierarchyCommands()
    {
        UnparentSelectionCommand.NotifyCanExecuteChanged();
        MoveSelectionUpCommand.NotifyCanExecuteChanged();
        MoveSelectionDownCommand.NotifyCanExecuteChanged();
    }
}
