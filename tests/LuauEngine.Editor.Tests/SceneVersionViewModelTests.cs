using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SceneVersionViewModelTests
{
    [Fact]
    public void EditsUndoAndRedoAdvanceSceneVersion()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        int initialVersion = viewModel.SceneVersion;

        viewModel.AddNodeCommand.Execute("Mesh");
        int afterAdd = viewModel.SceneVersion;
        viewModel.UndoCommand.Execute(null);
        int afterUndo = viewModel.SceneVersion;
        viewModel.RedoCommand.Execute(null);
        int afterRedo = viewModel.SceneVersion;

        Assert.True(afterAdd > initialVersion);
        Assert.True(afterUndo > afterAdd);
        Assert.True(afterRedo > afterUndo);
    }

    [Fact]
    public void TransformEditAndNewSceneAdvanceSceneVersion()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        SceneNode player = viewModel.RootNodes[0].Children[3];
        int initialVersion = viewModel.SceneVersion;

        player.Transform.PositionX = 5.0;
        int afterEdit = viewModel.SceneVersion;
        viewModel.CancelDiscardCommand.Execute(null);
        viewModel.NewSceneCommand.Execute(null);
        viewModel.ConfirmDiscardCommand.Execute(null);
        int afterNewScene = viewModel.SceneVersion;

        Assert.True(afterEdit > initialVersion);
        Assert.True(afterNewScene > afterEdit);
    }

    [Fact]
    public void ProjectAssetsIsNullWithoutAProject()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();

        Assert.Null(viewModel.ProjectAssets);
    }

    [Fact]
    public async Task SavingInsideAProjectExposesProjectAssets()
    {
        using TempAssetProject project = new();
        string scenePath = Path.Combine(project.AssetsPath, "main.scene");
        FakeSceneFileDialog dialog = new() { SavePath = scenePath };
        MainWindowViewModel viewModel = new(dialog);
        int initialVersion = viewModel.SceneVersion;

        await viewModel.SaveSceneCommand.ExecuteAsync(null);

        Assert.NotNull(viewModel.ProjectAssets);
        Assert.True(viewModel.SceneVersion > initialVersion);
    }
}
