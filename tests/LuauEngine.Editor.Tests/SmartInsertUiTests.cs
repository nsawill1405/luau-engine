using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class SmartInsertUiTests
{
    private const int WindowWidth = 1280;
    private const int WindowHeight = 800;
    private const int GroundIndex = 2;

    [AvaloniaFact]
    public void DockedPanelTitlesAppearOnceAndInnerHeadersStayHidden()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);

        HierarchyPanel hierarchy = window.GetVisualDescendants().OfType<HierarchyPanel>().Single();
        InspectorPanel inspector = window.GetVisualDescendants().OfType<InspectorPanel>().Single();
        Border hierarchyHeader = FindNamedDescendant<Border>(hierarchy, "TitleHeaderBorder");
        Border inspectorHeader = FindNamedDescendant<Border>(inspector, "TitleHeaderBorder");

        Assert.False(hierarchyHeader.IsVisible);
        Assert.False(inspectorHeader.IsVisible);
        Assert.Single(VisibleTextBlocks(window, "Explorer"));
        Assert.Single(VisibleTextBlocks(window, "Properties"));
        CaptureWindow(window, ArtifactPath("dock-titles.png"));
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void SmartInsertPopupShowsAndClickingOptionInsertsChild()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        SceneNode ground = viewModel.RootNodes[0].Children[GroundIndex];

        viewModel.OpenSmartInsertCommand.Execute(ground);
        Dispatcher.UIThread.RunJobs();

        HierarchyPanel hierarchy = window.GetVisualDescendants().OfType<HierarchyPanel>().Single();
        Border popup = FindNamedDescendant<Border>(hierarchy, "SmartInsertPopup");
        Assert.True(popup.IsEffectivelyVisible);
        Assert.Contains(
            window.GetVisualDescendants().OfType<TextBlock>(),
            textBlock => textBlock.Text == "Into \"Ground\"");
        CaptureWindow(window, ArtifactPath("smart-insert.png"));

        viewModel.SmartInsertFilter = "sprite";
        Dispatcher.UIThread.RunJobs();
        Button optionButton = hierarchy.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.Classes.Contains("smartOption"))
            .Where(button => button.IsEffectivelyVisible)
            .Single();

        optionButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.False(viewModel.IsSmartInsertOpen);
        Assert.Equal(SceneNodeKind.Sprite, viewModel.SelectedNode!.Kind);
        LuauEngine.Scene.SceneObjectId parentId = viewModel.SelectedNode.RequireSceneObject().ParentId!.Value;
        Assert.Equal(ground.RequireSceneObject().Id.Value, parentId.Value);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void ExplorerRowsContainSmartAddButtonShownByRowHover()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        HierarchyPanel hierarchy = window.GetVisualDescendants().OfType<HierarchyPanel>().Single();
        TreeView tree = hierarchy.GetVisualDescendants().OfType<TreeView>().Single();
        TreeViewItem rootItem = Assert.IsType<TreeViewItem>(tree.ContainerFromIndex(0));
        List<TreeViewItem> rows = rootItem.GetRealizedContainers().OfType<TreeViewItem>().ToList();
        Assert.NotEmpty(rows);

        TreeViewItem row = rows[0];
        Button smartAdd = row.GetVisualDescendants()
            .OfType<Button>()
            .Single(button => button.Name == "SmartAddButton" && button.Classes.Contains("smartAdd"));
        Assert.False(smartAdd.IsVisible);

        Grid rowGrid = smartAdd.GetVisualAncestors().OfType<Grid>().First();
        Point rowPoint = new(rowGrid.Bounds.Width - 4.0, rowGrid.Bounds.Height / 2.0);
        Point? windowPoint = rowGrid.TranslatePoint(rowPoint, window);
        Assert.NotNull(windowPoint);
        window.MouseMove(windowPoint.Value, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        string detail = "row " + row.Bounds + ", grid " + rowGrid.Bounds + ", point " + windowPoint.Value
            + ", pointer " + rowGrid.IsPointerOver;
        Assert.True(smartAdd.IsVisible, detail);

        Point? buttonPoint = smartAdd.TranslatePoint(new Point(9.0, 9.0), window);
        Assert.NotNull(buttonPoint);
        window.MouseDown(buttonPoint.Value, MouseButton.Left, RawInputModifiers.None);
        window.MouseUp(buttonPoint.Value, MouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.IsSmartInsertOpen);
        Assert.Same(row.DataContext, viewModel.SmartInsertTargetNode);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void SearchBoxEnterInsertsFirstOptionAndEscapeClosesPopup()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        SceneNode ground = viewModel.RootNodes[0].Children[GroundIndex];
        viewModel.OpenSmartInsertCommand.Execute(ground);
        Dispatcher.UIThread.RunJobs();

        HierarchyPanel hierarchy = window.GetVisualDescendants().OfType<HierarchyPanel>().Single();
        TextBox searchBox = FindNamedDescendant<TextBox>(hierarchy, "SmartInsertSearchBox");
        Assert.True(searchBox.IsFocused);
        searchBox.Text = "sprite";
        Dispatcher.UIThread.RunJobs();
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(SceneNodeKind.Sprite, viewModel.SelectedNode!.Kind);
        Assert.False(viewModel.IsSmartInsertOpen);

        viewModel.OpenSmartInsertCommand.Execute(ground);
        Dispatcher.UIThread.RunJobs();
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Dispatcher.UIThread.RunJobs();

        Assert.False(viewModel.IsSmartInsertOpen);
        Assert.Null(viewModel.SmartInsertTargetNode);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    private static T FindNamedDescendant<T>(Control root, string name) where T : Control
    {
        T? match = root.GetVisualDescendants()
            .OfType<T>()
            .FirstOrDefault(control => control.Name == name);
        Assert.NotNull(match);
        return match;
    }

    private static List<TextBlock> VisibleTextBlocks(Control root, string text)
    {
        return root.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(textBlock => textBlock.Text == text)
            .Where(textBlock => textBlock.IsEffectivelyVisible)
            .ToList();
    }

    private static string ArtifactPath(string fileName)
    {
        string outputDir = Path.Combine(FindRepositoryRoot(), "artifacts", "ui-verify");
        Directory.CreateDirectory(outputDir);
        return Path.Combine(outputDir, fileName);
    }

    private static void CaptureWindow(MainWindow window, string outputPath)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        frame.Save(outputPath);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "LuauEngine.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find LuauEngine.sln above the test output directory.");
    }
}
