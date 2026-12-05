using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public void ConstructorCreatesStarterScene()
    {
        var viewModel = CreateViewModel();

        Assert.Single(viewModel.RootNodes);
        Assert.Equal("Main Scene", viewModel.RootNodes[0].Name);
        Assert.True(viewModel.RootNodes[0].IsSceneRoot);
        Assert.Equal(5, viewModel.EntityCount);
        Assert.Equal(5, viewModel.Document.Objects.Count);
        Assert.Equal(5, viewModel.RootNodes[0].Children.Count);
        Assert.False(viewModel.IsDirty);
        Assert.Equal("Untitled", viewModel.SceneFileName);
        Assert.Equal("Edit mode", viewModel.ModeText);
        Assert.Equal(viewModel.RootNodes[0], viewModel.SelectedNode);
    }

    [Fact]
    public void PlayAndStopUpdateEditorState()
    {
        var viewModel = CreateViewModel();

        viewModel.TogglePlayCommand.Execute(null);

        Assert.True(viewModel.IsPlaying);
        Assert.Equal("Play mode", viewModel.ModeText);
        Assert.Equal("Stop", viewModel.PlayButtonText);
        Assert.True(viewModel.CanPause);

        viewModel.TogglePlayCommand.Execute(null);

        Assert.False(viewModel.IsPlaying);
        Assert.Equal("Edit mode", viewModel.ModeText);
        Assert.Equal("Play", viewModel.PlayButtonText);
        Assert.False(viewModel.CanPause);
    }

    [Fact]
    public void PauseOnlyChangesStateWhilePlaying()
    {
        var viewModel = CreateViewModel();

        viewModel.TogglePauseCommand.Execute(null);
        Assert.False(viewModel.IsPaused);

        viewModel.TogglePlayCommand.Execute(null);
        viewModel.TogglePauseCommand.Execute(null);

        Assert.True(viewModel.IsPaused);
        Assert.Equal("Paused", viewModel.ModeText);
        Assert.Equal("Resume", viewModel.PauseButtonText);
    }

    [Fact]
    public void AddNodeSelectsNewNodeAndUpdatesCount()
    {
        var viewModel = CreateViewModel();
        var initialCount = viewModel.EntityCount;

        viewModel.AddNodeCommand.Execute("Mesh");

        Assert.Equal(initialCount + 1, viewModel.EntityCount);
        Assert.NotNull(viewModel.SelectedNode);
        Assert.Equal(SceneNodeKind.Mesh, viewModel.SelectedNode.Kind);
        Assert.Equal("Mesh", viewModel.SelectedNode.Name);
        SceneObject sceneObject = viewModel.SelectedNode.RequireSceneObject();
        Assert.Contains(sceneObject, viewModel.Document.Objects);
        Assert.NotNull(sceneObject.GetComponent<TransformComponent>());
        Assert.NotNull(sceneObject.GetComponent<MeshRendererComponent>());
        Assert.True(viewModel.IsDirty);
    }

    [Fact]
    public void AddNodeParentsUnderSelectedObject()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        viewModel.AddNodeCommand.Execute("Mesh");
        SceneNode parent = viewModel.SelectedNode!;

        viewModel.AddNodeCommand.Execute("DirectionalLight");

        SceneNode light = viewModel.SelectedNode!;
        Assert.Contains(light, parent.Children);
        Assert.Equal(parent.RequireSceneObject().Id, light.RequireSceneObject().ParentId);
        Assert.Equal(LightKind.Directional, light.RequireSceneObject().GetComponent<LightComponent>()!.Kind);
    }

    [Fact]
    public void DeleteSelectionRemovesNodeAndSelectsParent()
    {
        var viewModel = CreateViewModel();
        viewModel.AddNodeCommand.Execute("Mesh");
        var addedNode = viewModel.SelectedNode;
        var parent = FindParent(viewModel.RootNodes[0], addedNode!);
        var initialCount = viewModel.EntityCount;

        viewModel.DeleteSelectionCommand.Execute(null);

        Assert.Equal(initialCount - 1, viewModel.EntityCount);
        Assert.Equal(parent, viewModel.SelectedNode);
        Assert.DoesNotContain(parent!.Children, node => ReferenceEquals(node, addedNode));
        Assert.DoesNotContain(addedNode!.RequireSceneObject(), viewModel.Document.Objects);
    }

    [Fact]
    public void DeleteSelectionRemovesChildObjectsFromDocument()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        viewModel.AddNodeCommand.Execute("Mesh");
        SceneNode parent = viewModel.SelectedNode!;
        viewModel.AddNodeCommand.Execute("Empty");
        viewModel.SelectedNode = parent;

        viewModel.DeleteSelectionCommand.Execute(null);

        Assert.Equal(5, viewModel.EntityCount);
        Assert.Equal(5, viewModel.Document.Objects.Count);
    }

    [Fact]
    public void RootCannotBeDeletedOrDuplicated()
    {
        MainWindowViewModel viewModel = CreateViewModel();

        Assert.False(viewModel.DeleteSelectionCommand.CanExecute(null));
        Assert.False(viewModel.DuplicateSelectionCommand.CanExecute(null));
    }

    [Fact]
    public void DuplicateSelectionCopiesChildrenAndSelectsClone()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        viewModel.AddNodeCommand.Execute("Mesh");
        SceneNode source = viewModel.SelectedNode!;
        viewModel.AddNodeCommand.Execute("Empty");
        SceneNode sourceChild = viewModel.SelectedNode!;
        viewModel.SelectedNode = source;

        viewModel.DuplicateSelectionCommand.Execute(null);

        SceneNode clone = viewModel.SelectedNode!;
        Assert.NotSame(source, clone);
        Assert.Equal(source.Name + " Copy", clone.Name);
        Assert.Single(clone.Children);
        Assert.Equal(sourceChild.Name, clone.Children[0].Name);
        Assert.NotEqual(source.RequireSceneObject().Id, clone.RequireSceneObject().Id);
        Assert.NotEqual(sourceChild.RequireSceneObject().Id, clone.Children[0].RequireSceneObject().Id);
        Assert.Equal(clone.RequireSceneObject().Id, clone.Children[0].RequireSceneObject().ParentId);
        Assert.NotNull(clone.RequireSceneObject().GetComponent<MeshRendererComponent>());
        Assert.Equal(9, viewModel.EntityCount);
    }

    [Fact]
    public void DuplicateSelectionPlacesCloneDirectlyAfterSource()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        SceneNode root = viewModel.RootNodes[0];
        SceneNode ground = root.Children[2];
        viewModel.SelectedNode = ground;

        viewModel.DuplicateSelectionCommand.Execute(null);

        SceneNode clone = viewModel.SelectedNode!;
        Assert.Equal("Ground Copy", clone.Name);
        Assert.Same(clone, root.Children[3]);
        List<SceneObject> topLevelObjects = viewModel.Document.GetChildren(null).ToList();
        Assert.Same(clone.RequireSceneObject(), topLevelObjects[3]);
    }

    [Fact]
    public void DuplicateSelectionCopiesComponentValuesWithoutSharingThem()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        SceneNode camera = viewModel.RootNodes[0].Children[0];
        viewModel.SelectedNode = camera;

        viewModel.DuplicateSelectionCommand.Execute(null);

        SceneNode clone = viewModel.SelectedNode!;
        TransformComponent sourceTransform = camera.RequireSceneObject().GetComponent<TransformComponent>()!;
        TransformComponent cloneTransform = clone.RequireSceneObject().GetComponent<TransformComponent>()!;
        Assert.NotSame(sourceTransform, cloneTransform);
        Assert.Equal(sourceTransform.Position, cloneTransform.Position);
        Assert.Equal(SceneNodeKind.Camera, clone.Kind);
    }

    [Fact]
    public void DuplicateTwiceUsesNumberedName()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        SceneNode hud = viewModel.RootNodes[0].Children[4];
        viewModel.SelectedNode = hud;
        viewModel.DuplicateSelectionCommand.Execute(null);
        viewModel.SelectedNode = hud;

        viewModel.DuplicateSelectionCommand.Execute(null);

        Assert.Equal("HUD Copy 2", viewModel.SelectedNode!.Name);
    }

    [Fact]
    public void NewSceneRequiresConfirmationBeforeResettingScene()
    {
        var viewModel = CreateViewModel();
        viewModel.AddNodeCommand.Execute("Mesh");
        var editedCount = viewModel.EntityCount;

        viewModel.NewSceneCommand.Execute(null);

        Assert.True(viewModel.IsDiscardConfirmationVisible);
        Assert.Equal(editedCount, viewModel.EntityCount);

        viewModel.ConfirmDiscardCommand.Execute(null);

        Assert.False(viewModel.IsDiscardConfirmationVisible);
        Assert.Equal(5, viewModel.EntityCount);
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void NewSceneWhenCleanSkipsConfirmation()
    {
        MainWindowViewModel viewModel = CreateViewModel();
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[0];

        viewModel.NewSceneCommand.Execute(null);

        Assert.False(viewModel.IsDiscardConfirmationVisible);
        Assert.Equal(viewModel.RootNodes[0], viewModel.SelectedNode);
        Assert.Equal(5, viewModel.EntityCount);
    }

    [Fact]
    public void CancelNewSceneKeepsCurrentScene()
    {
        var viewModel = CreateViewModel();
        viewModel.AddNodeCommand.Execute("Mesh");
        var editedCount = viewModel.EntityCount;

        viewModel.NewSceneCommand.Execute(null);
        viewModel.CancelDiscardCommand.Execute(null);

        Assert.False(viewModel.IsDiscardConfirmationVisible);
        Assert.Equal(editedCount, viewModel.EntityCount);
        Assert.True(viewModel.IsDirty);
    }

    [Fact]
    public void AssetFilterMatchesNamesAndPaths()
    {
        var viewModel = CreateViewModel();

        viewModel.AssetFilter = "movement";

        Assert.Single(viewModel.FilteredAssets);
        Assert.Equal("Player Movement", viewModel.FilteredAssets[0].Name);
    }

    private static MainWindowViewModel CreateViewModel()
    {
        return new MainWindowViewModel(new FakeSceneFileDialog());
    }

    private static SceneNode? FindParent(SceneNode root, SceneNode target)
    {
        foreach (var child in root.Children)
        {
            if (ReferenceEquals(child, target))
            {
                return root;
            }

            var parent = FindParent(child, target);
            if (parent is not null)
            {
                return parent;
            }
        }

        return null;
    }
}
