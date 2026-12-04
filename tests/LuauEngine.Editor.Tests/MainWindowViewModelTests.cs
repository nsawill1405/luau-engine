using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public void ConstructorCreatesStarterScene()
    {
        var viewModel = new MainWindowViewModel();

        Assert.Single(viewModel.RootNodes);
        Assert.Equal("Main Scene", viewModel.RootNodes[0].Name);
        Assert.Equal(5, viewModel.EntityCount);
        Assert.Equal("Edit mode", viewModel.ModeText);
        Assert.Equal(viewModel.RootNodes[0], viewModel.SelectedNode);
    }

    [Fact]
    public void PlayAndStopUpdateEditorState()
    {
        var viewModel = new MainWindowViewModel();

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
        var viewModel = new MainWindowViewModel();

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
        var viewModel = new MainWindowViewModel();
        var initialCount = viewModel.EntityCount;

        viewModel.AddNodeCommand.Execute("Mesh");

        Assert.Equal(initialCount + 1, viewModel.EntityCount);
        Assert.NotNull(viewModel.SelectedNode);
        Assert.Equal(SceneNodeKind.Mesh, viewModel.SelectedNode.Kind);
        Assert.Equal("Mesh", viewModel.SelectedNode.Name);
    }

    [Fact]
    public void DeleteSelectionRemovesNodeAndSelectsParent()
    {
        var viewModel = new MainWindowViewModel();
        viewModel.AddNodeCommand.Execute("Mesh");
        var addedNode = viewModel.SelectedNode;
        var parent = FindParent(viewModel.RootNodes[0], addedNode!);
        var initialCount = viewModel.EntityCount;

        viewModel.DeleteSelectionCommand.Execute(null);

        Assert.Equal(initialCount - 1, viewModel.EntityCount);
        Assert.Equal(parent, viewModel.SelectedNode);
        Assert.DoesNotContain(parent!.Children, node => ReferenceEquals(node, addedNode));
    }

    [Fact]
    public void DuplicateSelectionCopiesChildrenAndSelectsClone()
    {
        var viewModel = new MainWindowViewModel();
        viewModel.AddNodeCommand.Execute("Mesh");
        var source = viewModel.SelectedNode!;
        source.Children.Add(new SceneNode("Child", SceneNodeKind.Empty));

        viewModel.DuplicateSelectionCommand.Execute(null);

        var clone = viewModel.SelectedNode!;
        Assert.NotSame(source, clone);
        Assert.Equal(source.Name + " Copy", clone.Name);
        Assert.Single(clone.Children);
    }

    [Fact]
    public void NewSceneRequiresConfirmationBeforeResettingScene()
    {
        var viewModel = new MainWindowViewModel();
        viewModel.AddNodeCommand.Execute("Mesh");
        var editedCount = viewModel.EntityCount;

        viewModel.NewSceneCommand.Execute(null);

        Assert.True(viewModel.IsNewSceneConfirmationVisible);
        Assert.Equal(editedCount, viewModel.EntityCount);

        viewModel.ConfirmNewSceneCommand.Execute(null);

        Assert.False(viewModel.IsNewSceneConfirmationVisible);
        Assert.Equal(5, viewModel.EntityCount);
    }

    [Fact]
    public void CancelNewSceneKeepsCurrentScene()
    {
        var viewModel = new MainWindowViewModel();
        viewModel.AddNodeCommand.Execute("Mesh");
        var editedCount = viewModel.EntityCount;

        viewModel.NewSceneCommand.Execute(null);
        viewModel.CancelNewSceneCommand.Execute(null);

        Assert.False(viewModel.IsNewSceneConfirmationVisible);
        Assert.Equal(editedCount, viewModel.EntityCount);
    }

    [Fact]
    public void AssetFilterMatchesNamesAndPaths()
    {
        var viewModel = new MainWindowViewModel();

        viewModel.AssetFilter = "movement";

        Assert.Single(viewModel.FilteredAssets);
        Assert.Equal("Player Movement", viewModel.FilteredAssets[0].Name);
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
