using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class HistoryFileStateTests
{
    private const int PlayerIndex = 3;

    [Fact]
    public void UndoBackToStarterSceneClearsDirty()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.RootNodes[0].Children[PlayerIndex].Name = "Hero";
        Assert.True(viewModel.IsDirty);

        viewModel.UndoCommand.Execute(null);
        Assert.False(viewModel.IsDirty);

        viewModel.RedoCommand.Execute(null);
        Assert.True(viewModel.IsDirty);
    }

    [Fact]
    public async Task UndoBackToSavedSceneClearsDirty()
    {
        using TempSceneFile file = new();
        FakeSceneFileDialog dialog = new() { SavePath = file.Path };
        MainWindowViewModel viewModel = new(dialog);
        viewModel.AddNodeCommand.Execute("Mesh");
        await viewModel.SaveSceneCommand.ExecuteAsync(null);
        viewModel.RootNodes[0].Children[PlayerIndex].Transform.ScaleX = 4.0;
        Assert.True(viewModel.IsDirty);

        viewModel.UndoCommand.Execute(null);
        Assert.False(viewModel.IsDirty);

        viewModel.UndoCommand.Execute(null);
        Assert.True(viewModel.IsDirty);
    }

    [Fact]
    public async Task NewSceneClearsHistory()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.RootNodes[0].Children[PlayerIndex].Name = "Hero";
        viewModel.UndoCommand.Execute(null);
        viewModel.RootNodes[0].Children[PlayerIndex].Name = "Hero";

        viewModel.NewSceneCommand.Execute(null);
        await viewModel.ConfirmDiscardCommand.ExecuteAsync(null);

        Assert.False(viewModel.UndoCommand.CanExecute(null));
        Assert.False(viewModel.RedoCommand.CanExecute(null));
        Assert.Equal("Undo", viewModel.UndoMenuText);
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public async Task OpenSceneClearsHistory()
    {
        using TempSceneFile file = new();
        string starterJson = SceneSerializer.Serialize(StarterSceneFactory.Create());
        File.WriteAllText(file.Path, starterJson);
        FakeSceneFileDialog dialog = new() { OpenPath = file.Path };
        MainWindowViewModel viewModel = new(dialog);
        viewModel.AddNodeCommand.Execute("Empty");

        viewModel.OpenSceneCommand.Execute(null);
        await viewModel.ConfirmDiscardCommand.ExecuteAsync(null);

        Assert.Equal(Path.GetFileName(file.Path), viewModel.SceneFileName);
        Assert.False(viewModel.UndoCommand.CanExecute(null));
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void CleanSceneAllowsCloseImmediately()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();

        bool canClose = viewModel.RequestClose();

        Assert.True(canClose);
        Assert.Equal(PendingSceneAction.None, viewModel.PendingSceneAction);
    }

    [Fact]
    public async Task DirtySceneAsksBeforeClosing()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.RootNodes[0].Children[PlayerIndex].Name = "Hero";
        int confirmCount = 0;
        viewModel.CloseConfirmed += (_, _) => confirmCount += 1;

        bool firstRequest = viewModel.RequestClose();
        Assert.False(firstRequest);
        Assert.Equal(PendingSceneAction.CloseWindow, viewModel.PendingSceneAction);
        Assert.Equal("Discard and Close", viewModel.DiscardButtonText);

        await viewModel.ConfirmDiscardCommand.ExecuteAsync(null);

        Assert.Equal(1, confirmCount);
        Assert.True(viewModel.RequestClose());
    }

    [Fact]
    public void CancellingCloseKeepsAsking()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.RootNodes[0].Children[PlayerIndex].Name = "Hero";
        viewModel.RequestClose();

        viewModel.CancelDiscardCommand.Execute(null);

        Assert.Equal(PendingSceneAction.None, viewModel.PendingSceneAction);
        Assert.Equal("Discard", viewModel.DiscardButtonText);
        Assert.False(viewModel.RequestClose());
    }
}
