using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Layout;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Editor.Views;
using Xunit;

namespace LuauEngine.Editor.Tests;

[Collection(HeadlessEditorCollection.Name)]
public sealed class DockLayoutTests
{
    [Fact]
    public void DefaultLayoutContainsAllFourPanels()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();

        foreach (DockPanelId panel in DockPanelMetadata.All)
        {
            Assert.NotNull(state.FindPane(panel));
        }

        Assert.Empty(state.FloatingPanels);
        Assert.Empty(state.HiddenPanels);
        Assert.True(state.IsValid());
    }

    [Fact]
    public void DefaultLayoutMatchesEditorProportions()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();
        DockSplitNode root = Assert.IsType<DockSplitNode>(state.Root);

        Assert.Equal(DockOrientation.Horizontal, root.Orientation);
        Assert.Equal(0.74, root.Ratio);
        DockSplitNode left = Assert.IsType<DockSplitNode>(root.First);
        DockSplitNode right = Assert.IsType<DockSplitNode>(root.Second);
        Assert.Equal(DockOrientation.Vertical, left.Orientation);
        Assert.Equal(DockOrientation.Vertical, right.Orientation);
    }

    [Fact]
    public void SerializationRoundTrips()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();
        state.MovePanel(DockPanelId.Explorer, DockPanelId.Viewport, DockDropZone.Center);
        string json = state.Serialize();

        bool parsed = DockLayoutState.TryDeserialize(json, out DockLayoutState restored);

        Assert.True(parsed);
        Assert.True(restored.IsValid());
        DockPaneNode viewportPane = Assert.IsType<DockPaneNode>(restored.FindPane(DockPanelId.Viewport));
        Assert.Contains(DockPanelId.Explorer, viewportPane.Panels);
    }

    [Fact]
    public void CorruptJsonFallsBackToDefault()
    {
        bool parsed = DockLayoutState.TryDeserialize("{ not json at all", out DockLayoutState state);

        Assert.False(parsed);
        Assert.True(state.IsValid());
        Assert.NotNull(state.FindPane(DockPanelId.Viewport));
    }

    [Fact]
    public void JsonMissingViewportFallsBackToDefault()
    {
        string json = "{\"Root\":{\"kind\":\"pane\",\"Panels\":[\"Explorer\"],\"ActivePanel\":\"Explorer\"},"
            + "\"FloatingPanels\":[],\"HiddenPanels\":[]}";

        bool parsed = DockLayoutState.TryDeserialize(json, out DockLayoutState state);

        Assert.False(parsed);
        Assert.NotNull(state.FindPane(DockPanelId.Viewport));
    }

    [Fact]
    public void MovePanelLeftSplitsTargetPane()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();

        state.MovePanel(DockPanelId.Explorer, DockPanelId.Viewport, DockDropZone.Left);

        DockPaneNode viewportPane = Assert.IsType<DockPaneNode>(state.FindPane(DockPanelId.Viewport));
        DockPaneNode explorerPane = Assert.IsType<DockPaneNode>(state.FindPane(DockPanelId.Explorer));
        Assert.NotSame(viewportPane, explorerPane);
        DockSplitNode root = Assert.IsType<DockSplitNode>(state.Root);
        Assert.Equal(DockOrientation.Horizontal, root.Orientation);
        Assert.True(state.IsValid());
    }

    [Fact]
    public void MovePanelCollapsesEmptiedPane()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();

        state.MovePanel(DockPanelId.Explorer, DockPanelId.Properties, DockDropZone.Center);

        DockPaneNode propertiesPane = Assert.IsType<DockPaneNode>(state.FindPane(DockPanelId.Properties));
        Assert.Contains(DockPanelId.Explorer, propertiesPane.Panels);
        Assert.Equal(DockPanelId.Explorer, propertiesPane.ActivePanel);
        Assert.True(state.IsValid());
    }

    [Fact]
    public void MovePanelCenterTabsPanelsTogetherAndActiveTabSwitches()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();

        state.MovePanel(DockPanelId.Explorer, DockPanelId.Properties, DockDropZone.Center);
        DockPaneNode pane = Assert.IsType<DockPaneNode>(state.FindPane(DockPanelId.Properties));
        Assert.Equal(DockPanelId.Explorer, pane.ActivePanel);

        state.SetActiveTab(DockPanelId.Properties);

        Assert.Equal(DockPanelId.Properties, pane.ActivePanel);
    }

    [Fact]
    public void MovePanelBottomSplitsVertically()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();

        state.MovePanel(DockPanelId.Properties, DockPanelId.Viewport, DockDropZone.Bottom);

        DockSplitNode? verticalSplit = FindVerticalSplitContainingViewport(state.Root);
        Assert.NotNull(verticalSplit);
        Assert.True(state.IsValid());
    }

    [Fact]
    public void MovePanelToRootEdgeWrapsRoot()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();

        state.MovePanelToRootEdge(DockPanelId.Explorer, DockDropZone.Left);

        DockSplitNode root = Assert.IsType<DockSplitNode>(state.Root);
        Assert.Equal(DockOrientation.Horizontal, root.Orientation);
        Assert.Equal(0.24, root.Ratio, 3);
        DockPaneNode firstPane = Assert.IsType<DockPaneNode>(root.First);
        Assert.Contains(DockPanelId.Explorer, firstPane.Panels);
        Assert.True(state.IsValid());
    }

    [Fact]
    public void FloatAndDockRoundTrip()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();

        state.FloatPanel(DockPanelId.Explorer);

        Assert.Contains(DockPanelId.Explorer, state.FloatingPanels);
        Assert.Null(state.FindPane(DockPanelId.Explorer));
        Assert.True(state.IsValid());

        state.DockFloatingPanel(DockPanelId.Explorer);

        Assert.Empty(state.FloatingPanels);
        Assert.NotNull(state.FindPane(DockPanelId.Explorer));
        Assert.True(state.IsValid());
    }

    [Fact]
    public void ViewportCannotFloatOrHide()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();

        state.FloatPanel(DockPanelId.Viewport);
        state.SetPanelVisible(DockPanelId.Viewport, false);

        Assert.Empty(state.FloatingPanels);
        Assert.Empty(state.HiddenPanels);
        Assert.NotNull(state.FindPane(DockPanelId.Viewport));
    }

    [Fact]
    public void TogglePanelVisibleHidesAndRestores()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();

        state.TogglePanelVisible(DockPanelId.Explorer);

        Assert.Contains(DockPanelId.Explorer, state.HiddenPanels);
        Assert.Null(state.FindPane(DockPanelId.Explorer));
        Assert.True(state.IsValid());

        state.TogglePanelVisible(DockPanelId.Explorer);

        Assert.Empty(state.HiddenPanels);
        Assert.NotNull(state.FindPane(DockPanelId.Explorer));
        Assert.True(state.IsValid());
    }

    [Fact]
    public void HidingPanelDoesNotLoseOtherPanels()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();

        state.SetPanelVisible(DockPanelId.BottomDock, false);
        state.SetPanelVisible(DockPanelId.Properties, false);

        Assert.True(state.IsValid());
        Assert.NotNull(state.FindPane(DockPanelId.Viewport));
        Assert.NotNull(state.FindPane(DockPanelId.Explorer));
    }

    [Fact]
    public void PresetsProduceValidLayouts()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();

        state.ApplyPreset("ExplorerLeft");
        Assert.True(state.IsValid());
        DockSplitNode root = Assert.IsType<DockSplitNode>(state.Root);
        DockPaneNode firstPane = Assert.IsType<DockPaneNode>(root.First);
        Assert.Contains(DockPanelId.Explorer, firstPane.Panels);

        state.ApplyPreset("SideBySide");
        Assert.True(state.IsValid());

        state.ApplyPreset("Default");
        Assert.True(state.IsValid());
        DockSplitNode defaultRoot = Assert.IsType<DockSplitNode>(state.Root);
        Assert.Equal(0.74, defaultRoot.Ratio);
    }

    [Fact]
    public void ResetToDefaultRestoresAfterChaos()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();
        state.FloatPanel(DockPanelId.Explorer);
        state.SetPanelVisible(DockPanelId.Properties, false);
        state.MovePanel(DockPanelId.BottomDock, DockPanelId.Viewport, DockDropZone.Center);

        state.ResetToDefault();

        Assert.True(state.IsValid());
        Assert.Empty(state.FloatingPanels);
        Assert.Empty(state.HiddenPanels);
        foreach (DockPanelId panel in DockPanelMetadata.All)
        {
            Assert.NotNull(state.FindPane(panel));
        }
    }

    [Fact]
    public void UpdateSplitRatioClamps()
    {
        DockLayoutState state = DockLayoutState.CreateDefault();
        DockSplitNode root = Assert.IsType<DockSplitNode>(state.Root);

        state.UpdateSplitRatio(root, 0.01);
        Assert.Equal(DockSplitNode.MinimumRatio, root.Ratio);

        state.UpdateSplitRatio(root, 0.99);
        Assert.Equal(DockSplitNode.MaximumRatio, root.Ratio);

        state.UpdateSplitRatio(root, 0.5);
        Assert.Equal(0.5, root.Ratio);
    }

    [Fact]
    public void StoreSavesAndLoadsLayout()
    {
        string path = Path.Combine(Path.GetTempPath(), "luau-dock-test-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            DockLayoutStore store = new(path);
            DockLayoutState state = DockLayoutState.CreateDefault();
            state.MovePanel(DockPanelId.Explorer, DockPanelId.Viewport, DockDropZone.Center);
            store.Save(state);

            DockLayoutState? loaded = store.Load();

            Assert.NotNull(loaded);
            DockPaneNode viewportPane = Assert.IsType<DockPaneNode>(loaded!.FindPane(DockPanelId.Viewport));
            Assert.Contains(DockPanelId.Explorer, viewportPane.Panels);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void StoreReturnsNullForMissingFile()
    {
        string path = Path.Combine(Path.GetTempPath(), "luau-dock-missing-" + Guid.NewGuid().ToString("N") + ".json");
        DockLayoutStore store = new(path);

        Assert.Null(store.Load());
    }

    [AvaloniaFact]
    public void DefaultWindowMountsAllPanelsAndSingleTabControl()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, 1280, 800);

        Assert.Single(window.GetVisualDescendants().OfType<ViewportPanel>());
        Assert.Single(window.GetVisualDescendants().OfType<HierarchyPanel>());
        Assert.Single(window.GetVisualDescendants().OfType<InspectorPanel>());
        Assert.Single(window.GetVisualDescendants().OfType<BottomDock>());
        Assert.Single(window.GetVisualDescendants().OfType<TabControl>());
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void ExplorerLeftPresetKeepsAllPanelsMounted()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, 1280, 800);

        viewModel.ApplyLayoutPresetCommand.Execute("ExplorerLeft");
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Single(window.GetVisualDescendants().OfType<ViewportPanel>());
        Assert.Single(window.GetVisualDescendants().OfType<HierarchyPanel>());
        Assert.Single(window.GetVisualDescendants().OfType<InspectorPanel>());
        Assert.Single(window.GetVisualDescendants().OfType<BottomDock>());
        Assert.Single(window.GetVisualDescendants().OfType<TabControl>());
        DockSplitNode root = Assert.IsType<DockSplitNode>(viewModel.DockLayout.Root);
        DockPaneNode firstPane = Assert.IsType<DockPaneNode>(root.First);
        Assert.Contains(DockPanelId.Explorer, firstPane.Panels);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void TabbingExplorerOntoPropertiesKeepsSingleInstances()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, 1280, 800);

        viewModel.MoveDockPanel(DockPanelId.Explorer, DockPanelId.Properties, DockDropZone.Center);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        // explorer is the active tab so it shows, properties is tucked behind it
        Assert.Single(window.GetVisualDescendants().OfType<HierarchyPanel>());
        Assert.Empty(window.GetVisualDescendants().OfType<InspectorPanel>());

        viewModel.ActivateDockTab(DockPanelId.Properties);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Empty(window.GetVisualDescendants().OfType<HierarchyPanel>());
        Assert.Single(window.GetVisualDescendants().OfType<InspectorPanel>());
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void HidingAndShowingPropertiesUpdatesVisualTree()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, 1280, 800);

        viewModel.TogglePanelVisibleCommand.Execute("Properties");
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Empty(window.GetVisualDescendants().OfType<InspectorPanel>());
        Assert.False(viewModel.IsPropertiesVisible);

        viewModel.TogglePanelVisibleCommand.Execute("Properties");
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Single(window.GetVisualDescendants().OfType<InspectorPanel>());
        Assert.True(viewModel.IsPropertiesVisible);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void ResetLayoutRestoresDefaultAfterMoves()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, 1280, 800);

        viewModel.MoveDockPanel(DockPanelId.Explorer, DockPanelId.Viewport, DockDropZone.Center);
        viewModel.ResetLayoutCommand.Execute(null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Single(window.GetVisualDescendants().OfType<ViewportPanel>());
        Assert.Single(window.GetVisualDescendants().OfType<HierarchyPanel>());
        Assert.Single(window.GetVisualDescendants().OfType<InspectorPanel>());
        Assert.Single(window.GetVisualDescendants().OfType<BottomDock>());
        DockSplitNode root = Assert.IsType<DockSplitNode>(viewModel.DockLayout.Root);
        Assert.Equal(0.74, root.Ratio);
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    [AvaloniaFact]
    public void HeadlessViewModelStartsInDefaultLayout()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();

        DockSplitNode root = Assert.IsType<DockSplitNode>(viewModel.DockLayout.Root);
        Assert.Equal(0.74, root.Ratio);
        Assert.Empty(viewModel.DockLayout.FloatingPanels);
    }

    [AvaloniaFact]
    public void FloatingExplorerMovesToWindowAndDocksBack()
    {
        MainWindowViewModel viewModel = HeadlessEditorWindow.CreateViewModel();
        MainWindow window = HeadlessEditorWindow.Show(viewModel, 1280, 800);

        viewModel.FloatDockPanel(DockPanelId.Explorer);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Empty(window.GetVisualDescendants().OfType<HierarchyPanel>());
        DockWorkspaceControl workspace = window.GetVisualDescendants().OfType<DockWorkspaceControl>().Single();
        Assert.True(workspace.FloatingWindows.ContainsKey(DockPanelId.Explorer));
        FloatingPanelWindow floating = workspace.FloatingWindows[DockPanelId.Explorer];
        Assert.Single(floating!.GetVisualDescendants().OfType<HierarchyPanel>());

        viewModel.DockFloatingPanel(DockPanelId.Explorer);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Single(window.GetVisualDescendants().OfType<HierarchyPanel>());
        HeadlessEditorWindow.CloseDiscardingChanges(window);
    }

    private static DockSplitNode? FindVerticalSplitContainingViewport(DockLayoutNode node)
    {
        if (node is DockSplitNode split)
        {
            bool holdsViewport = ContainsPanel(split.First, DockPanelId.Viewport)
                || ContainsPanel(split.Second, DockPanelId.Viewport);
            bool holdsProperties = ContainsPanel(split.First, DockPanelId.Properties)
                || ContainsPanel(split.Second, DockPanelId.Properties);
            if (split.Orientation == DockOrientation.Vertical && holdsViewport && holdsProperties)
            {
                return split;
            }

            return FindVerticalSplitContainingViewport(split.First)
                ?? FindVerticalSplitContainingViewport(split.Second);
        }

        return null;
    }

    private static bool ContainsPanel(DockLayoutNode node, DockPanelId panel)
    {
        if (node is DockPaneNode pane)
        {
            return pane.Panels.Contains(panel);
        }

        DockSplitNode split = (DockSplitNode)node;
        return ContainsPanel(split.First, panel) || ContainsPanel(split.Second, panel);
    }
}
