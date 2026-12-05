using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Input;
using LuauEngine.Editor.Views;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class SiblingOrderUiTests
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 800;

    [AvaloniaFact]
    public void AltArrowsReorderTheSelectedRowWhileTheOutlinerHasFocus()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        SceneNode sun = viewModel.RootNodes[0].Children[1];
        viewModel.SelectedNode = sun;
        Dispatcher.UIThread.RunJobs();
        TreeViewItem sunRow = window.GetVisualDescendants()
            .OfType<TreeViewItem>()
            .First(item => item.DataContext == sun);
        sunRow.Focus();
        EditorShortcuts shortcuts = EditorShortcuts.ForCurrentPlatform();

        HeadlessKeyboard.Press(window, shortcuts.MoveUp, PhysicalKey.ArrowUp);

        Assert.Same(sun, viewModel.RootNodes[0].Children[0]);
        Assert.Same(sun, viewModel.SelectedNode);

        HeadlessKeyboard.Press(window, shortcuts.MoveDown, PhysicalKey.ArrowDown);
        HeadlessKeyboard.Press(window, shortcuts.MoveDown, PhysicalKey.ArrowDown);

        Assert.Same(sun, viewModel.RootNodes[0].Children[2]);
        Assert.Same(sun, viewModel.SelectedNode);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }
}
