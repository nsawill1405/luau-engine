using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class WindowCloseUiTests
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 800;

    [AvaloniaFact]
    public void CleanWindowClosesImmediately()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        bool wasClosed = false;
        window.Closed += (_, _) => wasClosed = true;

        window.Close();
        Dispatcher.UIThread.RunJobs();

        Assert.True(wasClosed);
        Assert.False(viewModel.IsDiscardConfirmationVisible);
    }

    [AvaloniaFact]
    public void DirtyWindowCloseShowsOverlayAndConfirmCloses()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        viewModel.RootNodes[0].Children[3].Name = "Hero";
        bool wasClosed = false;
        window.Closed += (_, _) => wasClosed = true;

        window.Close();
        Dispatcher.UIThread.RunJobs();

        Assert.False(wasClosed);
        Assert.True(window.IsVisible);
        Assert.Equal(PendingSceneAction.CloseWindow, viewModel.PendingSceneAction);
        Button discardButton = FindVisibleButton(window, "Discard and Close");

        discardButton.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(wasClosed);
    }

    [AvaloniaFact]
    public void CancelKeepsDirtyWindowOpen()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        viewModel.RootNodes[0].Children[3].Name = "Hero";
        bool wasClosed = false;
        window.Closed += (_, _) => wasClosed = true;
        window.Close();
        Dispatcher.UIThread.RunJobs();
        Button cancelButton = FindVisibleButton(window, "Cancel");

        cancelButton.Command!.Execute(null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(wasClosed);
        Assert.False(viewModel.IsDiscardConfirmationVisible);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    private static Button FindVisibleButton(MainWindow window, string content)
    {
        foreach (Button button in window.GetVisualDescendants().OfType<Button>())
        {
            bool matches = Equals(button.Content, content);
            if (matches && button.IsEffectivelyVisible)
            {
                return button;
            }
        }

        throw new InvalidOperationException("No visible button reads '" + content + "'.");
    }
}
