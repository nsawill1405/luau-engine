using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class UndoRedoViewModelTests
{
    private const int StarterObjectCount = 5;
    private const int GroundIndex = 2;
    private const int PlayerIndex = 3;

    [Fact]
    public void AddNodeUndoesAndRedoes()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.AddNodeCommand.Execute("Mesh");
        Guid addedId = SelectedId(viewModel);
        Assert.Equal("Undo Add Mesh", viewModel.UndoMenuText);

        viewModel.UndoCommand.Execute(null);

        Assert.Equal(StarterObjectCount, viewModel.RootNodes[0].Children.Count);
        Assert.Equal(StarterObjectCount, viewModel.EntityCount);
        Assert.Same(viewModel.RootNodes[0], viewModel.SelectedNode);
        Assert.Equal("Redo Add Mesh", viewModel.RedoMenuText);

        viewModel.RedoCommand.Execute(null);

        Assert.Equal(StarterObjectCount + 1, viewModel.EntityCount);
        Assert.Equal(addedId, SelectedId(viewModel));
    }

    [Fact]
    public void DeleteUndoRestoresSubtreeWithSameIdsAndPosition()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode ground = viewModel.RootNodes[0].Children[GroundIndex];
        Guid groundId = ground.RequireSceneObject().Id.Value;
        viewModel.SelectedNode = ground;
        viewModel.AddNodeCommand.Execute("Empty");
        Guid childId = SelectedId(viewModel);
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[GroundIndex];
        viewModel.DeleteSelectionCommand.Execute(null);
        Assert.Equal("Undo Delete Ground", viewModel.UndoMenuText);

        viewModel.UndoCommand.Execute(null);

        SceneNode restored = viewModel.RootNodes[0].Children[GroundIndex];
        Assert.Equal(groundId, restored.RequireSceneObject().Id.Value);
        Assert.Equal(childId, restored.Children.Single().RequireSceneObject().Id.Value);
        Assert.Equal(groundId, SelectedId(viewModel));
        Assert.Equal(StarterObjectCount + 1, viewModel.EntityCount);

        viewModel.RedoCommand.Execute(null);

        Assert.Equal(StarterObjectCount - 1, viewModel.EntityCount);
        Assert.Null(viewModel.Document.FindObject(new SceneObjectId(groundId)));
    }

    [Fact]
    public void DuplicateUndoesAndRedoes()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode player = viewModel.RootNodes[0].Children[PlayerIndex];
        Guid playerId = player.RequireSceneObject().Id.Value;
        viewModel.SelectedNode = player;
        viewModel.DuplicateSelectionCommand.Execute(null);
        Assert.Equal("Undo Duplicate Player", viewModel.UndoMenuText);

        viewModel.UndoCommand.Execute(null);

        Assert.Equal(StarterObjectCount, viewModel.EntityCount);
        Assert.Equal(playerId, SelectedId(viewModel));

        viewModel.RedoCommand.Execute(null);

        Assert.Equal(StarterObjectCount + 1, viewModel.EntityCount);
        Assert.Equal("Player Copy", viewModel.RootNodes[0].Children[PlayerIndex + 1].Name);
        Assert.Equal("Player Copy", viewModel.SelectedNode!.Name);
    }

    [Fact]
    public void AddScriptUndoesAndRedoes()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[GroundIndex];
        viewModel.AddScriptComponentCommand.Execute(null);
        Assert.Equal("Undo Add Script", viewModel.UndoMenuText);

        viewModel.UndoCommand.Execute(null);

        Assert.False(viewModel.SelectedNode!.HasComponent<ScriptComponent>());
        Assert.True(viewModel.AddScriptComponentCommand.CanExecute(null));

        viewModel.RedoCommand.Execute(null);

        Assert.True(viewModel.SelectedNode!.HasComponent<ScriptComponent>());
        Assert.False(viewModel.AddScriptComponentCommand.CanExecute(null));
    }

    [Fact]
    public void RepeatedRenamesOfOneObjectUndoInOneStep()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode player = viewModel.RootNodes[0].Children[PlayerIndex];
        viewModel.SelectedNode = player;
        player.Name = "Hero";
        player.Name = "Hero Two";
        Assert.Equal("Undo Rename Player", viewModel.UndoMenuText);

        viewModel.UndoCommand.Execute(null);

        Assert.Equal("Player", viewModel.RootNodes[0].Children[PlayerIndex].Name);
        Assert.Equal("Player", viewModel.SelectedNode!.Name);
        Assert.False(viewModel.UndoCommand.CanExecute(null));
        Assert.Equal("Undo", viewModel.UndoMenuText);

        viewModel.RedoCommand.Execute(null);

        Assert.Equal("Hero Two", viewModel.RootNodes[0].Children[PlayerIndex].Name);
    }

    [Fact]
    public void RepeatedEditsOfOneTransformFieldUndoInOneStep()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode player = viewModel.RootNodes[0].Children[PlayerIndex];
        double originalY = player.Transform.PositionY;
        player.Transform.PositionX = 1.0;
        player.Transform.PositionX = 2.0;
        player.Transform.PositionX = 3.0;
        player.Transform.PositionY = 9.0;

        viewModel.UndoCommand.Execute(null);

        TransformState afterFirstUndo = viewModel.RootNodes[0].Children[PlayerIndex].Transform;
        Assert.Equal(3.0, afterFirstUndo.PositionX);
        Assert.Equal(originalY, afterFirstUndo.PositionY);
        Assert.Equal("Undo Edit Transform", viewModel.UndoMenuText);

        viewModel.UndoCommand.Execute(null);

        TransformState afterSecondUndo = viewModel.RootNodes[0].Children[PlayerIndex].Transform;
        Assert.Equal(0.0, afterSecondUndo.PositionX);
        Assert.False(viewModel.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void UnchangedValuesDoNotRecord()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode player = viewModel.RootNodes[0].Children[PlayerIndex];

        player.Name = "Player";
        player.Name = "   ";
        player.Transform.PositionX = player.Transform.PositionX;

        Assert.False(viewModel.UndoCommand.CanExecute(null));
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void RestoringDoesNotRecordHistory()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.RootNodes[0].Children[PlayerIndex].Name = "Hero";

        viewModel.UndoCommand.Execute(null);

        Assert.False(viewModel.UndoCommand.CanExecute(null));
        Assert.True(viewModel.RedoCommand.CanExecute(null));

        viewModel.RedoCommand.Execute(null);

        Assert.True(viewModel.UndoCommand.CanExecute(null));
        Assert.False(viewModel.RedoCommand.CanExecute(null));
    }

    [Fact]
    public void UndoRestoresSelectionFromBeforeTheEdit()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode camera = viewModel.RootNodes[0].Children[0];
        Guid cameraId = camera.RequireSceneObject().Id.Value;
        viewModel.SelectedNode = camera;
        viewModel.RootNodes[0].Children[PlayerIndex].Name = "Hero";
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[GroundIndex];

        viewModel.UndoCommand.Execute(null);

        Assert.Equal(cameraId, SelectedId(viewModel));
    }

    private static Guid SelectedId(MainWindowViewModel viewModel)
    {
        SceneNode selected = viewModel.SelectedNode ?? throw new InvalidOperationException("Nothing is selected.");
        return selected.RequireSceneObject().Id.Value;
    }
}
