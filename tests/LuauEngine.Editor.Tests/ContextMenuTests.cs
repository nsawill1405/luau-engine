using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class ContextMenuTests
{
    private const int WindowWidth = 1440;
    private const int WindowHeight = 900;

    [Fact]
    public void ResetTransformZeroesPositionRotationAndRestoresScaleWithUndo()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.AddNodeCommand.Execute("Empty");
        SceneNode node = viewModel.SelectedNode!;
        TransformComponent transform = node.RequireSceneObject().GetComponent<TransformComponent>()!;
        transform.Position = new Vector3(4f, 5f, 6f);
        transform.RotationDegrees = new Vector3(10f, 20f, 30f);
        transform.Scale = new Vector3(2f, 2f, 2f);

        viewModel.ResetSelectedTransformCommand.Execute(null);

        Assert.Equal(Vector3.Zero, transform.Position);
        Assert.Equal(Vector3.Zero, transform.RotationDegrees);
        Assert.Equal(Vector3.One, transform.Scale);

        viewModel.UndoCommand.Execute(null);
        TransformComponent restored = viewModel.SelectedNode!.RequireSceneObject().GetComponent<TransformComponent>()!;
        Assert.Equal(new Vector3(4f, 5f, 6f), restored.Position);
        Assert.Equal(new Vector3(10f, 20f, 30f), restored.RotationDegrees);
        Assert.Equal(new Vector3(2f, 2f, 2f), restored.Scale);

        viewModel.RedoCommand.Execute(null);
        TransformComponent redone = viewModel.SelectedNode!.RequireSceneObject().GetComponent<TransformComponent>()!;
        Assert.Equal(Vector3.Zero, redone.Position);
    }

    [Fact]
    public void ResetPositionRotationAndScaleActIndependently()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.AddNodeCommand.Execute("Empty");
        TransformComponent transform = viewModel.SelectedNode!.RequireSceneObject().GetComponent<TransformComponent>()!;
        transform.Position = new Vector3(4f, 5f, 6f);
        transform.RotationDegrees = new Vector3(10f, 20f, 30f);
        transform.Scale = new Vector3(3f, 3f, 3f);

        viewModel.ResetSelectedPositionCommand.Execute(null);
        Assert.Equal(Vector3.Zero, transform.Position);
        Assert.Equal(new Vector3(10f, 20f, 30f), transform.RotationDegrees);
        Assert.Equal(new Vector3(3f, 3f, 3f), transform.Scale);

        viewModel.ResetSelectedRotationCommand.Execute(null);
        Assert.Equal(Vector3.Zero, transform.RotationDegrees);
        Assert.Equal(new Vector3(3f, 3f, 3f), transform.Scale);

        viewModel.ResetSelectedScaleCommand.Execute(null);
        Assert.Equal(Vector3.One, transform.Scale);

        viewModel.UndoCommand.Execute(null);
        TransformComponent afterUndo = viewModel.SelectedNode!.RequireSceneObject().GetComponent<TransformComponent>()!;
        Assert.Equal(new Vector3(3f, 3f, 3f), afterUndo.Scale);
    }

    [Fact]
    public void ResetTransformIsNoOpForSceneRoot()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.SelectedNode = viewModel.RootNodes[0];

        viewModel.ResetSelectedTransformCommand.Execute(null);

        Assert.False(viewModel.UndoCommand.CanExecute(null));
    }

    [Fact]
    public void ResetComponentRestoresDefaultsAndSupportsUndo()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        viewModel.AddNodeCommand.Execute("DirectionalLight");
        SceneNode node = viewModel.SelectedNode!;
        LightComponent light = node.RequireSceneObject().GetComponent<LightComponent>()!;
        light.Intensity = 4.5;
        SceneComponent lightEntry = node.Components.First(component => component.Component is LightComponent);

        viewModel.ResetComponentCommand.Execute(lightEntry);

        LightComponent reset = viewModel.SelectedNode!.RequireSceneObject().GetComponent<LightComponent>()!;
        Assert.Equal(1.0, reset.Intensity);

        viewModel.UndoCommand.Execute(null);
        LightComponent restored = viewModel.SelectedNode!.RequireSceneObject().GetComponent<LightComponent>()!;
        Assert.Equal(4.5, restored.Intensity);

        viewModel.RedoCommand.Execute(null);
        LightComponent redone = viewModel.SelectedNode!.RequireSceneObject().GetComponent<LightComponent>()!;
        Assert.Equal(1.0, redone.Intensity);
    }

    [Fact]
    public void AttachAssetToSelectedAddsScriptComponent()
    {
        using TempAssetProject project = new();
        string scenePath = project.WriteAsset("scenes/main.scene", SceneSerializer.Serialize(new SceneDocument()));
        project.WriteAsset("scripts/hero.luau", "return {}\n");
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog());
        viewModel.OpenScenePath(scenePath);
        viewModel.AddNodeCommand.Execute("Empty");
        SceneNode node = viewModel.SelectedNode!;
        Assert.Null(node.RequireSceneObject().GetComponent<ScriptComponent>());

        viewModel.NavigateToFolderCommand.Execute("assets/scripts");
        AssetBrowserEntry scriptEntry = viewModel.CurrentFolderEntries.Single();
        viewModel.AttachAssetToSelectedCommand.Execute(scriptEntry);

        Assert.NotNull(node.RequireSceneObject().GetComponent<ScriptComponent>());
    }

    [Fact]
    public void DuplicateAssetEntryCreatesCopyWithUniqueName()
    {
        using TempAssetProject project = new();
        string scenePath = project.WriteAsset("scenes/main.scene", SceneSerializer.Serialize(new SceneDocument()));
        project.WriteAsset("scripts/hero.luau", "return {}\n");
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog());
        viewModel.OpenScenePath(scenePath);
        viewModel.NavigateToFolderCommand.Execute("assets/scripts");
        AssetBrowserEntry scriptEntry = viewModel.CurrentFolderEntries.Single();

        viewModel.DuplicateAssetEntryCommand.Execute(scriptEntry);
        Assert.True(File.Exists(Path.Combine(project.AssetsPath, "scripts", "hero_copy.luau")));

        AssetBrowserEntry refreshedEntry = viewModel.CurrentFolderEntries.Single(entry => entry.Name == "hero.luau");
        viewModel.DuplicateAssetEntryCommand.Execute(refreshedEntry);
        Assert.True(File.Exists(Path.Combine(project.AssetsPath, "scripts", "hero_copy_2.luau")));
    }

    [Fact]
    public void DeleteAssetEntryRemovesFileInsideAssets()
    {
        using TempAssetProject project = new();
        string scenePath = project.WriteAsset("scenes/main.scene", SceneSerializer.Serialize(new SceneDocument()));
        string scriptPath = project.WriteAsset("scripts/doomed.luau", "return {}\n");
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog());
        viewModel.OpenScenePath(scenePath);
        viewModel.NavigateToFolderCommand.Execute("assets/scripts");
        AssetBrowserEntry entry = viewModel.CurrentFolderEntries.Single();

        viewModel.DeleteAssetEntryCommand.Execute(entry);

        Assert.False(File.Exists(scriptPath));
    }

    [Fact]
    public void DeleteAssetEntryRefusesPathsOutsideAssets()
    {
        using TempAssetProject project = new();
        string scenePath = project.WriteAsset("scenes/main.scene", SceneSerializer.Serialize(new SceneDocument()));
        string outsidePath = Path.Combine(project.RootPath, "outside.luau");
        File.WriteAllText(outsidePath, "return {}\n");
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog());
        viewModel.OpenScenePath(scenePath);
        AssetBrowserEntry outsideEntry = new(
            "outside.luau",
            "outside.luau",
            "../outside.luau",
            outsidePath,
            isFolder: false,
            AssetEntryKind.Script,
            "Luau Script",
            "LUAU",
            string.Empty);

        viewModel.DeleteAssetEntryCommand.Execute(outsideEntry);

        Assert.True(File.Exists(outsidePath));
    }

    [AvaloniaFact]
    public void ExplorerTreeHasRichContextMenu()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);

        HierarchyPanel hierarchy = window.GetVisualDescendants().OfType<HierarchyPanel>().Single();
        TreeView tree = hierarchy.GetVisualDescendants().OfType<TreeView>().Single();

        Assert.NotNull(tree.ContextMenu);
        List<string> headers = MenuHeaders(tree.ContextMenu!);
        Assert.Contains("Insert Object", headers);
        Assert.Contains("Add Luau Script", headers);
        Assert.Contains("Focus in Viewport", headers);
        Assert.Contains("Duplicate", headers);
        Assert.Contains("Delete", headers);
        Assert.Contains("Reset Transform", headers);
        Assert.Contains("Save as Prefab", headers);
        Assert.Contains("Copy Name", headers);
        Assert.Contains("Expand All", headers);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void RightClickingExplorerRowSelectsNode()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        viewModel.AddNodeCommand.Execute("Empty");
        viewModel.AddNodeCommand.Execute("Empty");
        SceneNode firstNode = viewModel.RootNodes[0].Children[0];
        viewModel.SelectedNode = viewModel.RootNodes[0].Children[1];
        Dispatcher.UIThread.RunJobs();

        HierarchyPanel hierarchy = window.GetVisualDescendants().OfType<HierarchyPanel>().Single();
        TreeView tree = hierarchy.GetVisualDescendants().OfType<TreeView>().Single();
        TreeViewItem? targetItem = tree.GetVisualDescendants()
            .OfType<TreeViewItem>()
            .FirstOrDefault(item => ReferenceEquals(item.DataContext, firstNode));
        Assert.NotNull(targetItem);
        Point itemCentre = new(targetItem.Bounds.Width * 0.5, targetItem.Bounds.Height * 0.5);
        Point? windowPoint = targetItem.TranslatePoint(itemCentre, window);
        Assert.NotNull(windowPoint);

        window.MouseDown(windowPoint.Value, MouseButton.Right, RawInputModifiers.None);
        window.MouseUp(windowPoint.Value, MouseButton.Right, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.Same(firstNode, viewModel.SelectedNode);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void ViewportRightClickWithoutDragOpensContextMenu()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        ViewportPanel viewport = window.GetVisualDescendants().OfType<ViewportPanel>().Single();
        Point centre = ViewportCentre(window, viewport);

        window.MouseDown(centre, MouseButton.Right, RawInputModifiers.None);
        window.MouseUp(centre, MouseButton.Right, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(viewport.ActiveViewportContextMenu);
        Assert.Equal(EditorCameraDefaultYaw(), viewModel.EditorCamera.YawDegrees, 3);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void ViewportRightDragOrbitsWithoutOpeningContextMenu()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        ViewportPanel viewport = window.GetVisualDescendants().OfType<ViewportPanel>().Single();
        Point start = ViewportCentre(window, viewport);
        Point end = new(start.X + 40.0, start.Y);

        window.MouseDown(start, MouseButton.Right, RawInputModifiers.None);
        window.MouseMove(end, RawInputModifiers.RightMouseButton);
        window.MouseUp(end, MouseButton.Right, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(viewport.ActiveViewportContextMenu);
        Assert.Equal(40.0 * ViewportPanel.OrbitDegreesPerPixel, viewModel.EditorCamera.YawDegrees, 3);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void ViewportContextMenuListsSelectionAndInsertActions()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        viewModel.AddNodeCommand.Execute("Mesh");
        Dispatcher.UIThread.RunJobs();
        ViewportPanel viewport = window.GetVisualDescendants().OfType<ViewportPanel>().Single();
        Point centre = ViewportCentre(window, viewport);

        window.MouseDown(centre, MouseButton.Right, RawInputModifiers.None);
        window.MouseUp(centre, MouseButton.Right, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        ContextMenu? menu = viewport.ActiveViewportContextMenu;
        Assert.NotNull(menu);
        List<string> headers = MenuHeaders(menu!);
        Assert.Contains("Focus Selected (F)", headers);
        Assert.Contains("Duplicate", headers);
        Assert.Contains("Delete", headers);
        Assert.Contains("Reset Transform", headers);
        Assert.Contains("Insert Object", headers);
        Assert.Contains("Tool", headers);
        Assert.Contains("Toggle Snap", headers);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void InspectorHasContextMenusOnScrollBackgroundAndTransformHeader()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);
        viewModel.AddNodeCommand.Execute("Mesh");
        Dispatcher.UIThread.RunJobs();

        InspectorPanel inspector = window.GetVisualDescendants().OfType<InspectorPanel>().Single();
        ScrollViewer scroller = inspector.GetVisualDescendants().OfType<ScrollViewer>().First();
        Assert.NotNull(scroller.ContextMenu);
        Assert.Contains("Add Component...", MenuHeaders(scroller.ContextMenu!));

        Border? transformHeader = inspector.GetVisualDescendants()
            .OfType<Border>()
            .FirstOrDefault(border => border.ContextMenu is not null
                && MenuHeaders(border.ContextMenu).Contains("Reset Position"));
        Assert.NotNull(transformHeader);

        // the object name box contract from the existing ui tests must survive the menu additions
        TextBox firstTextBox = inspector.GetVisualDescendants().OfType<TextBox>().First();
        Assert.Equal(viewModel.SelectedNode!.Name, firstTextBox.Text);

        bool hasComponentCardMenu = inspector.GetVisualDescendants()
            .OfType<Border>()
            .Any(border => border.ContextMenu is not null
                && MenuHeaders(border.ContextMenu).Contains("Reset Component"));
        Assert.True(hasComponentCardMenu);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void BottomDockConsoleAssetAndFolderControlsHaveContextMenus()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, WindowWidth, WindowHeight);

        BottomDock dock = window.GetVisualDescendants().OfType<BottomDock>().Single();
        ListBox consoleList = dock.GetVisualDescendants().OfType<ListBox>()
            .First(list => list.Name == "ConsoleList");
        Assert.NotNull(consoleList.ContextMenu);
        Assert.Contains("Copy All Output", MenuHeaders(consoleList.ContextMenu!));
        Assert.Contains("Clear Output", MenuHeaders(consoleList.ContextMenu!));

        // the assets tab content only enters the visual tree once its tab is selected
        TabControl tabs = window.GetVisualDescendants().OfType<TabControl>().Single();
        tabs.SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();

        TreeView folderTree = dock.GetVisualDescendants().OfType<TreeView>()
            .First(tree => tree.Name == "AssetFolderTree");
        Assert.NotNull(folderTree.ContextMenu);
        Assert.Contains("New Folder", MenuHeaders(folderTree.ContextMenu!));
        Assert.Contains("Copy Relative Path", MenuHeaders(folderTree.ContextMenu!));

        ListBox gridList = dock.GetVisualDescendants().OfType<ListBox>()
            .First(list => list.Name == "AssetGridList");
        Grid? parentGrid = gridList.Parent as Grid;
        Assert.NotNull(parentGrid?.ContextMenu);
        Assert.Contains("Attach to Selected Object", MenuHeaders(parentGrid!.ContextMenu!));
        Assert.Contains("Duplicate", MenuHeaders(parentGrid.ContextMenu!));
        Assert.Contains("Delete", MenuHeaders(parentGrid.ContextMenu!));
        Assert.Contains("Copy Asset ID", MenuHeaders(parentGrid.ContextMenu!));
        Assert.Contains("Import Files...", MenuHeaders(parentGrid.ContextMenu!));
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    private static double EditorCameraDefaultYaw()
    {
        MainWindowViewModel fresh = HeadlessEditorWindow.CreateViewModel();
        return fresh.EditorCamera.YawDegrees;
    }

    private static Point ViewportCentre(MainWindow window, ViewportPanel viewport)
    {
        Point localCentre = new(viewport.Bounds.Width * 0.5, viewport.Bounds.Height * 0.5);
        Point? windowPoint = viewport.TranslatePoint(localCentre, window);
        Assert.NotNull(windowPoint);
        return windowPoint.Value;
    }

    private static List<string> MenuHeaders(ContextMenu menu)
    {
        List<string> headers = new();
        foreach (object? item in menu.Items)
        {
            if (item is MenuItem menuItem && menuItem.Header is string header)
            {
                headers.Add(header);
            }
        }

        return headers;
    }
}
