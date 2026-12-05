using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// the starter scene has five top-level objects: Main Camera, Sun, Ground, Player, HUD
public sealed class SiblingOrderTests
{
    private static readonly string[] StarterOrder = { "Main Camera", "Sun", "Ground", "Player", "HUD" };

    [Fact]
    public void DropBeforeAndAfterInsertNextToTheTargetUnderItsParent()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode ground = Node(viewModel, "Ground");
        viewModel.ReparentNode(Node(viewModel, "Sun"), ground);
        viewModel.ReparentNode(Node(viewModel, "Player"), ground);

        SceneNode camera = Node(viewModel, "Main Camera");
        bool movedBefore = viewModel.DropNode(camera, Node(viewModel, "Player"), OutlinerDropZone.Before);
        bool movedAfter = viewModel.DropNode(Node(viewModel, "HUD"), Node(viewModel, "Sun"), OutlinerDropZone.After);

        Assert.True(movedBefore);
        Assert.True(movedAfter);
        Assert.Equal(new[] { "Ground" }, Names(viewModel.RootNodes[0]));
        Assert.Equal(new[] { "Sun", "HUD", "Main Camera", "Player" }, Names(ground));
        Assert.Equal(new[] { "Sun", "HUD", "Main Camera", "Player" }, DocumentChildNames(viewModel.Document, ground));
    }

    [Fact]
    public void DropIntoAppendsAndDropOnMainSceneAppendsAtTopLevel()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode ground = Node(viewModel, "Ground");
        viewModel.ReparentNode(Node(viewModel, "Sun"), ground);

        viewModel.DropNode(Node(viewModel, "Main Camera"), ground, OutlinerDropZone.Into);
        Assert.Equal(new[] { "Sun", "Main Camera" }, Names(ground));

        viewModel.DropNode(Node(viewModel, "Sun"), viewModel.RootNodes[0], OutlinerDropZone.Before);
        Assert.Equal(new[] { "Ground", "Player", "HUD", "Sun" }, Names(viewModel.RootNodes[0]));
        Assert.Null(Node(viewModel, "Sun").RequireSceneObject().ParentId);
    }

    [Fact]
    public void MoveNodeReordersAmongSiblingsAndKeepsTheLocalTransform()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode ground = Node(viewModel, "Ground");
        foreach (string name in new[] { "Main Camera", "Sun", "Player" })
        {
            viewModel.ReparentNode(Node(viewModel, name), ground);
        }

        SceneNode player = Node(viewModel, "Player");
        Vector3 positionBefore = player.RequireSceneObject().GetComponent<TransformComponent>()!.Position;

        bool moved = viewModel.MoveNode(player, ground, 0);

        Assert.True(moved);
        Assert.Equal(new[] { "Player", "Main Camera", "Sun" }, Names(ground));
        Assert.Equal(new[] { "Player", "Main Camera", "Sun" }, DocumentChildNames(viewModel.Document, ground));
        Assert.Equal(positionBefore, player.RequireSceneObject().GetComponent<TransformComponent>()!.Position);
        Assert.Equal("Undo Reorder Player", viewModel.UndoMenuText);

        viewModel.MoveNode(Node(viewModel, "Player"), ground, 2);
        Assert.Equal(new[] { "Main Camera", "Sun", "Player" }, Names(ground));
    }

    [Fact]
    public void MoveNodeReordersTopLevelObjectsAndUndoesInOneStep()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();

        bool moved = viewModel.MoveNode(Node(viewModel, "HUD"), null, 1);

        Assert.True(moved);
        string[] expected = { "Main Camera", "HUD", "Sun", "Ground", "Player" };
        Assert.Equal(expected, Names(viewModel.RootNodes[0]));
        Assert.Equal(expected, viewModel.Document.GetChildren(null).Select(sceneObject => sceneObject.Name));
        Assert.True(viewModel.IsDirty);

        viewModel.UndoCommand.Execute(null);

        Assert.Equal(StarterOrder, Names(viewModel.RootNodes[0]));
        Assert.False(viewModel.IsDirty);
        Assert.False(viewModel.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void MoveNodeRejectsCyclesAndOutOfRangeIndexes()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode ground = Node(viewModel, "Ground");
        SceneNode player = Node(viewModel, "Player");
        viewModel.ReparentNode(player, ground);
        string sceneBefore = SceneSerializer.Serialize(viewModel.Document);

        bool underChild = viewModel.MoveNode(ground, player, 0);
        bool underSelf = viewModel.MoveNode(ground, ground, 0);
        bool dropInsideOwnSubtree = viewModel.DropNode(ground, player, OutlinerDropZone.Before);

        Assert.False(underChild);
        Assert.False(underSelf);
        Assert.False(dropInsideOwnSubtree);
        Assert.False(viewModel.CanDropNode(ground, player));
        Assert.True(viewModel.CanDropNode(player, Node(viewModel, "Sun")));
        Assert.Contains("under itself or one of its children", InspectorTestScene.LastWarning(viewModel));
        Assert.Throws<ArgumentOutOfRangeException>(() => viewModel.MoveNode(player, null, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => viewModel.MoveNode(player, null, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => viewModel.MoveNode(player, ground, 1));
        Assert.Equal(sceneBefore, SceneSerializer.Serialize(viewModel.Document));
        Assert.Equal("Undo Reparent Player", viewModel.UndoMenuText);
    }

    [Fact]
    public void MovesThatChangeNothingRecordNoHistory()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode sun = Node(viewModel, "Sun");

        bool samePlace = viewModel.MoveNode(sun, null, 1);
        bool ontoItself = viewModel.DropNode(sun, sun, OutlinerDropZone.Before);
        bool beforeNextSibling = viewModel.DropNode(sun, Node(viewModel, "Ground"), OutlinerDropZone.Before);
        bool appendLastChild = viewModel.ReparentNode(Node(viewModel, "HUD"), null);

        Assert.False(samePlace);
        Assert.False(ontoItself);
        Assert.False(beforeNextSibling);
        Assert.False(appendLastChild);
        Assert.False(viewModel.UndoCommand.CanExecute(null));
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void SaveAndLoadKeepTheOrderAndTheRuntimeWorldSeesTheSameOrder()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode ground = Node(viewModel, "Ground");
        viewModel.ReparentNode(Node(viewModel, "Main Camera"), ground);
        viewModel.ReparentNode(Node(viewModel, "Sun"), ground);
        viewModel.ReparentNode(Node(viewModel, "HUD"), ground);
        viewModel.MoveNode(Node(viewModel, "HUD"), ground, 0);
        viewModel.MoveNode(Node(viewModel, "Player"), null, 0);
        string[] expectedChildren = { "HUD", "Main Camera", "Sun" };
        string[] expectedTopLevel = { "Player", "Ground" };

        SceneDocument loaded = SceneSerializer.Deserialize(SceneSerializer.Serialize(viewModel.Document));
        SceneNode loadedRoot = SceneNodeTreeBuilder.BuildRoot(loaded, (_, _) => { }, (_, _) => { });

        Assert.Equal(expectedTopLevel, Names(loadedRoot));
        Assert.Equal(expectedChildren, Names(loadedRoot.Children[1]));
        EcsWorld world = SceneWorldFactory.CreateWorld(loaded);
        Assert.Equal(expectedTopLevel, RuntimeChildNames(world, null));
        Entity groundEntity = FindEntity(world, "Ground");
        Assert.Equal(expectedChildren, RuntimeChildNames(world, groundEntity));
    }

    [Fact]
    public void MoveUpAndDownStepThroughSiblingsAndStopAtTheEdges()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.SelectedNode = Node(viewModel, "Main Camera");
        Assert.False(viewModel.MoveSelectionUpCommand.CanExecute(null));
        Assert.True(viewModel.MoveSelectionDownCommand.CanExecute(null));

        viewModel.MoveSelectionDownCommand.Execute(null);

        Assert.Equal(new[] { "Sun", "Main Camera", "Ground", "Player", "HUD" }, Names(viewModel.RootNodes[0]));
        Assert.True(viewModel.MoveSelectionUpCommand.CanExecute(null));

        viewModel.SelectedNode = Node(viewModel, "HUD");
        Assert.False(viewModel.MoveSelectionDownCommand.CanExecute(null));
        viewModel.MoveSelectionUpCommand.Execute(null);
        Assert.Equal(new[] { "Sun", "Main Camera", "Ground", "HUD", "Player" }, Names(viewModel.RootNodes[0]));
        Assert.True(viewModel.MoveSelectionDownCommand.CanExecute(null));

        viewModel.SelectedNode = viewModel.RootNodes[0];
        Assert.False(viewModel.MoveSelectionUpCommand.CanExecute(null));
        Assert.False(viewModel.MoveSelectionDownCommand.CanExecute(null));

        SceneNode ground = Node(viewModel, "Ground");
        viewModel.ReparentNode(Node(viewModel, "Sun"), ground);
        Assert.False(viewModel.MoveSelectionUpCommand.CanExecute(null));
        Assert.False(viewModel.MoveSelectionDownCommand.CanExecute(null));

        viewModel.SelectedNode = Node(viewModel, "Player");
        viewModel.TogglePlayCommand.Execute(null);
        Assert.False(viewModel.MoveSelectionUpCommand.CanExecute(null));
        viewModel.TogglePlayCommand.Execute(null);
        Assert.True(viewModel.MoveSelectionUpCommand.CanExecute(null));
    }

    [Fact]
    public void RowFractionPicksTheDropZone()
    {
        Assert.Equal(OutlinerDropZone.Before, OutlinerDropZones.FromRowFraction(0.1));
        Assert.Equal(OutlinerDropZone.Into, OutlinerDropZones.FromRowFraction(0.25));
        Assert.Equal(OutlinerDropZone.Into, OutlinerDropZones.FromRowFraction(0.5));
        Assert.Equal(OutlinerDropZone.Into, OutlinerDropZones.FromRowFraction(0.75));
        Assert.Equal(OutlinerDropZone.After, OutlinerDropZones.FromRowFraction(0.9));
    }

    private static SceneNode Node(MainWindowViewModel viewModel, string name)
    {
        return FindByName(viewModel.RootNodes[0], name)
            ?? throw new InvalidOperationException("No node named " + name + ".");
    }

    private static SceneNode? FindByName(SceneNode parent, string name)
    {
        foreach (SceneNode child in parent.Children)
        {
            if (child.Name == name)
            {
                return child;
            }

            SceneNode? found = FindByName(child, name);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private static List<string> Names(SceneNode parent)
    {
        return parent.Children.Select(child => child.Name).ToList();
    }

    private static List<string> DocumentChildNames(SceneDocument document, SceneNode parent)
    {
        SceneObjectId parentId = parent.RequireSceneObject().Id;
        return document.GetChildren(parentId).Select(sceneObject => sceneObject.Name).ToList();
    }

    // runtime systems walk children in entity id order, and ids are handed out in document order
    private static List<string> RuntimeChildNames(EcsWorld world, Entity? parent)
    {
        List<(Entity Entity, string Name)> children = new();
        foreach ((Entity entity, NameComponent name) in world.Query<NameComponent>())
        {
            bool hasParent = world.TryGetComponent(entity, out HierarchyComponent? hierarchy);
            bool isChild = parent is null ? !hasParent : hasParent && hierarchy!.Parent == parent.Value;
            if (isChild)
            {
                children.Add((entity, name.Value));
            }
        }

        return children.OrderBy(child => child.Entity.Id).Select(child => child.Name).ToList();
    }

    private static Entity FindEntity(EcsWorld world, string name)
    {
        return world.Query<NameComponent>().Single(pair => pair.Component.Value == name).Entity;
    }
}
