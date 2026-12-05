using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class InspectorStructureEditingTests
{
    private const int CameraIndex = 0;
    private const int GroundIndex = 2;
    private const int PlayerIndex = 3;
    private const int StarterObjectCount = 5;

    [Fact]
    public void RemoveComponentUndoesAndRedoes()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode player = viewModel.RootNodes[0].Children[PlayerIndex];
        viewModel.SelectedNode = player;
        SceneComponent script = viewModel.FindComponentEditor("Luau Script").Component;
        Assert.False(viewModel.AddScriptComponentCommand.CanExecute(null));

        viewModel.RemoveComponentCommand.Execute(script);

        Assert.Null(player.RequireSceneObject().GetComponent<ScriptComponent>());
        Assert.DoesNotContain(viewModel.SelectedComponents, editor => editor.Name == "Luau Script");
        Assert.True(viewModel.AddScriptComponentCommand.CanExecute(null));
        Assert.True(viewModel.IsDirty);
        Assert.Equal("Undo Remove Luau Script", viewModel.UndoMenuText);

        viewModel.UndoCommand.Execute(null);

        SceneObject restored = viewModel.SelectedNode!.RequireSceneObject();
        Assert.Equal("Player", restored.Name);
        Assert.NotNull(restored.GetComponent<ScriptComponent>());
        Assert.Contains(viewModel.SelectedComponents, editor => editor.Name == "Luau Script");
        Assert.False(viewModel.IsDirty);

        viewModel.RedoCommand.Execute(null);

        Assert.Null(viewModel.SelectedNode!.RequireSceneObject().GetComponent<ScriptComponent>());
    }

    [Fact]
    public void TransformCannotBeRemoved()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[CameraIndex];
        // the transform never appears as a card; the dedicated transform section edits it instead
        Assert.DoesNotContain(viewModel.SelectedComponents, editor => editor.Name == "Transform");
        EngineComponent transform = viewModel.SelectedNode!.RequireSceneObject().Components
            .First(component => component is TransformComponent);
        Assert.False(viewModel.RemoveComponentCommand.CanExecute(SceneComponent.Describe(transform)));
        Assert.True(viewModel.FindComponentEditor("Camera").CanRemove);
    }

    [Fact]
    public async Task RemovalThatBreaksTheSceneIsRejected()
    {
        using TempSceneFile file = new();
        MainWindowViewModel viewModel = await InspectorTestScene.OpenAsync(file);
        SceneNode crate = InspectorTestScene.Select(viewModel, InspectorTestScene.CrateName);
        SceneComponent collider = viewModel.FindComponentEditor("Box Collider").Component;
        string sceneBefore = SceneSerializer.Serialize(viewModel.Document);

        viewModel.RemoveComponentCommand.Execute(collider);

        Assert.Equal(sceneBefore, SceneSerializer.Serialize(viewModel.Document));
        Assert.Contains(crate.Components, component => component.Name == "Box Collider");
        Assert.False(viewModel.UndoCommand.CanExecute(null));
        string warning = InspectorTestScene.LastWarning(viewModel);
        Assert.Contains("Could not remove Box Collider", warning);
        Assert.Contains("rigidbody but no collider", warning);
    }

    [Fact]
    public void RemovalIsBlockedWhilePlaying()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[CameraIndex];
        SceneComponent camera = viewModel.FindComponentEditor("Camera").Component;

        viewModel.TogglePlayCommand.Execute(null);

        Assert.False(viewModel.RemoveComponentCommand.CanExecute(camera));
        viewModel.TogglePlayCommand.Execute(null);
        Assert.True(viewModel.RemoveComponentCommand.CanExecute(camera));
    }

    [Fact]
    public void ReparentKeepsLocalTransformAndUndoes()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode root = viewModel.RootNodes[0];
        SceneNode ground = root.Children[GroundIndex];
        SceneNode player = root.Children[PlayerIndex];
        Guid playerId = player.RequireSceneObject().Id.Value;
        Vector3 positionBefore = player.RequireSceneObject().GetComponent<TransformComponent>()!.Position;

        bool moved = viewModel.ReparentNode(player, ground);

        Assert.True(moved);
        Assert.Same(player, ground.Children.Single());
        Assert.DoesNotContain(player, root.Children);
        Assert.Equal(ground.RequireSceneObject().Id, player.RequireSceneObject().ParentId);
        Assert.Equal(positionBefore, player.RequireSceneObject().GetComponent<TransformComponent>()!.Position);
        Assert.Same(player, viewModel.SelectedNode);
        Assert.True(viewModel.UnparentSelectionCommand.CanExecute(null));
        Assert.Equal("Undo Reparent Player", viewModel.UndoMenuText);
        SceneDocument saved = SceneSerializer.Deserialize(SceneSerializer.Serialize(viewModel.Document));
        Assert.Equal(ground.RequireSceneObject().Id, saved.FindObject(new SceneObjectId(playerId))!.ParentId);

        viewModel.UndoCommand.Execute(null);

        SceneNode restoredRoot = viewModel.RootNodes[0];
        Assert.Equal(StarterObjectCount, restoredRoot.Children.Count);
        Assert.Equal(playerId, restoredRoot.Children[PlayerIndex].RequireSceneObject().Id.Value);
        Assert.Empty(restoredRoot.Children[GroundIndex].Children);
        Assert.False(viewModel.IsDirty);

        viewModel.RedoCommand.Execute(null);

        Assert.Single(viewModel.RootNodes[0].Children[GroundIndex].Children);
    }

    [Fact]
    public void UnparentMovesToTopLevelAsLastChild()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode root = viewModel.RootNodes[0];
        SceneNode camera = root.Children[CameraIndex];
        SceneNode ground = root.Children[GroundIndex];
        viewModel.ReparentNode(camera, ground);
        Assert.Equal(StarterObjectCount - 1, root.Children.Count);

        viewModel.UnparentSelectionCommand.Execute(null);

        Assert.Same(camera, root.Children.Last());
        Assert.Null(camera.RequireSceneObject().ParentId);
        Assert.Same(camera.RequireSceneObject(), viewModel.Document.Objects.Last());
        Assert.False(viewModel.UnparentSelectionCommand.CanExecute(null));
    }

    [Fact]
    public void ReparentUnderSelfOrDescendantIsRejected()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode root = viewModel.RootNodes[0];
        SceneNode ground = root.Children[GroundIndex];
        SceneNode player = root.Children[PlayerIndex];
        viewModel.ReparentNode(player, ground);
        string sceneBefore = SceneSerializer.Serialize(viewModel.Document);

        bool movedUnderChild = viewModel.ReparentNode(ground, player);
        bool movedUnderSelf = viewModel.ReparentNode(ground, ground);

        Assert.False(movedUnderChild);
        Assert.False(movedUnderSelf);
        Assert.Equal(sceneBefore, SceneSerializer.Serialize(viewModel.Document));
        Assert.Equal("Undo Reparent Player", viewModel.UndoMenuText);
        Assert.Contains("under itself or one of its children", InspectorTestScene.LastWarning(viewModel));
    }

    [Fact]
    public void ReparentIsBlockedWhilePlaying()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode root = viewModel.RootNodes[0];
        viewModel.TogglePlayCommand.Execute(null);

        bool moved = viewModel.ReparentNode(root.Children[PlayerIndex], root.Children[GroundIndex]);

        Assert.False(moved);
        Assert.Empty(root.Children[GroundIndex].Children);
        viewModel.TogglePlayCommand.Execute(null);
    }
}
