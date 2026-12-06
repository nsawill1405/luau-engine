using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using LuauEngine.Editor.Core.Layout;
using LuauEngine.Editor.Core.ViewModels;

namespace LuauEngine.Editor.Views;

// hosts the four persistent editor panels inside a split-and-tab layout rebuilt from DockLayoutState
public partial class DockWorkspaceControl : UserControl
{
    private static readonly IBrush PaneBarBrush = new SolidColorBrush(Color.Parse("#1A1C22"));
    private static readonly IBrush PaneBorderBrush = new SolidColorBrush(Color.Parse("#2A2D36"));
    private static readonly IBrush ActiveTabTextBrush = new SolidColorBrush(Color.Parse("#ECEEF2"));
    private static readonly IBrush InactiveTabTextBrush = new SolidColorBrush(Color.Parse("#8A91A0"));
    private static readonly IBrush AccentBrush = new SolidColorBrush(Color.Parse("#38A3FF"));
    private static readonly IBrush PreviewFillBrush = new SolidColorBrush(Color.Parse("#4438A3FF"));
    private static readonly IBrush PreviewBorderBrush = new SolidColorBrush(Color.Parse("#FF38A3FF"));

    private readonly ViewportPanel viewportPanel = new();
    private readonly HierarchyPanel hierarchyPanel = new();
    private readonly InspectorPanel inspectorPanel = new();
    private readonly BottomDock bottomDock = new();
    private readonly Grid contentGrid = new();
    private readonly Border dropPreview;
    private readonly Dictionary<DockPanelId, FloatingPanelWindow> floatingWindows = new();
    private readonly Dictionary<Control, ContentControl> panelPlacement = new();
    private readonly Dictionary<Control, object> panelRoots = new();
    private readonly List<PaneHostEntry> paneHosts = new();
    private int rebuildGeneration;

    private MainWindowViewModel? viewModel;
    private bool rebuilding;

    private sealed record PaneHostEntry(DockPaneNode Pane, Border Host, ContentControl Content);

    public DockWorkspaceControl()
    {
        Focusable = true;
        hierarchyPanel.SetValue(InputElement.IsEnabledProperty, true);
        dropPreview = new Border
        {
            Background = PreviewFillBrush,
            BorderBrush = PreviewBorderBrush,
            BorderThickness = new Thickness(2),
            IsHitTestVisible = false,
            IsVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };

        Grid overlayGrid = new();
        overlayGrid.Children.Add(contentGrid);
        overlayGrid.Children.Add(dropPreview);
        Content = overlayGrid;

        PointerMoved += OnWorkspacePointerMoved;
        PointerReleased += OnWorkspacePointerReleased;
        PointerCaptureLost += OnWorkspacePointerCaptureLost;
        KeyDown += OnWorkspaceKeyDown;
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (viewModel is not null)
        {
            viewModel.DockLayoutChanged -= OnDockLayoutChanged;
        }

        viewModel = DataContext as MainWindowViewModel;
        if (viewModel is not null)
        {
            viewModel.DockLayoutChanged += OnDockLayoutChanged;
            BindEditability();
            Rebuild();
        }
    }

    private void BindEditability()
    {
        if (viewModel is null)
        {
            return;
        }

        string canEdit = nameof(MainWindowViewModel.CanEditScene);
        hierarchyPanel.Bind(InputElement.IsEnabledProperty, new Avalonia.Data.Binding(canEdit));
        inspectorPanel.Bind(InputElement.IsEnabledProperty, new Avalonia.Data.Binding(canEdit));
    }

    private void OnDockLayoutChanged(object? sender, EventArgs e)
    {
        Rebuild();
    }

    public IReadOnlyDictionary<DockPanelId, FloatingPanelWindow> FloatingWindows => floatingWindows;

    public void CloseAllFloatingWindows()
    {
        foreach (FloatingPanelWindow window in floatingWindows.Values.ToList())
        {
            window.SuppressRedock = true;
            window.Close();
        }

        floatingWindows.Clear();
    }

    private void Rebuild()
    {
        if (viewModel is null || rebuilding)
        {
            return;
        }

        rebuilding = true;
        rebuildGeneration++;
        try
        {
            CancelDrag();
            DetachAllPanels();
            contentGrid.Children.Clear();
            paneHosts.Clear();

            Control rootVisual = BuildNode(viewModel.DockLayout.Root);
            contentGrid.Children.Add(rootVisual);
            PlaceDockedPanels();
            SyncFloatingWindows();
        }
        finally
        {
            rebuilding = false;
        }
    }

    private void DetachAllPanels()
    {
        foreach (KeyValuePair<Control, ContentControl> pair in panelPlacement)
        {
            if (ReferenceEquals(pair.Value.Content, pair.Key))
            {
                pair.Value.Content = null;
            }

            panelRoots.Remove(pair.Key);
        }

        panelPlacement.Clear();
    }

    private void Place(Control control, ContentControl host, object root)
    {
        panelPlacement[control] = host;
        bool sameRoot = panelRoots.TryGetValue(control, out object? currentRoot) && ReferenceEquals(currentRoot, root);
        panelRoots[control] = root;

        if (ReferenceEquals(host.Content, control))
        {
            return;
        }

        // cross-root reparenting mid-pass corrupts layout invalidation, so the insert
        // waits one dispatcher turn; same-root moves are safe to apply immediately
        if (sameRoot)
        {
            host.Content = control;
            return;
        }

        int generation = rebuildGeneration;
        Avalonia.Threading.Dispatcher.UIThread.Post(
            () =>
            {
                if (generation == rebuildGeneration
                    && panelPlacement.TryGetValue(control, out ContentControl? currentHost)
                    && ReferenceEquals(currentHost, host))
                {
                    host.Content = control;
                }
            },
            Avalonia.Threading.DispatcherPriority.Background);
    }

    private Control ControlForPanel(DockPanelId panel)
    {
        return panel switch
        {
            DockPanelId.Viewport => viewportPanel,
            DockPanelId.Explorer => hierarchyPanel,
            DockPanelId.Properties => inspectorPanel,
            DockPanelId.BottomDock => bottomDock,
            _ => throw new ArgumentOutOfRangeException(nameof(panel))
        };
    }

    private Control BuildNode(DockLayoutNode node)
    {
        if (node is DockPaneNode pane)
        {
            return BuildPaneHost(pane);
        }

        DockSplitNode split = (DockSplitNode)node;
        return BuildSplit(split);
    }

    private Control BuildSplit(DockSplitNode split)
    {
        Grid grid = new();
        bool horizontal = split.Orientation == DockOrientation.Horizontal;
        GridLength firstLength = new(split.Ratio, GridUnitType.Star);
        GridLength secondLength = new(1.0 - split.Ratio, GridUnitType.Star);
        GridLength gutter = new(6.0, GridUnitType.Pixel);

        if (horizontal)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(firstLength));
            grid.ColumnDefinitions.Add(new ColumnDefinition(gutter));
            grid.ColumnDefinitions.Add(new ColumnDefinition(secondLength));
        }
        else
        {
            grid.RowDefinitions.Add(new RowDefinition(firstLength));
            grid.RowDefinitions.Add(new RowDefinition(gutter));
            grid.RowDefinitions.Add(new RowDefinition(secondLength));
        }

        Control firstVisual = BuildNode(split.First);
        Control secondVisual = BuildNode(split.Second);
        GridSplitter splitter = new()
        {
            ResizeBehavior = GridResizeBehavior.PreviousAndNext,
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };

        if (horizontal)
        {
            splitter.Width = 6;
            Grid.SetColumn(firstVisual, 0);
            Grid.SetColumn(splitter, 1);
            Grid.SetColumn(secondVisual, 2);
        }
        else
        {
            splitter.Height = 6;
            Grid.SetRow(firstVisual, 0);
            Grid.SetRow(splitter, 1);
            Grid.SetRow(secondVisual, 2);
        }

        splitter.DragCompleted += (_, _) => CommitSplitRatio(grid, split, horizontal);
        grid.Children.Add(firstVisual);
        grid.Children.Add(splitter);
        grid.Children.Add(secondVisual);
        return grid;
    }

    private void CommitSplitRatio(Grid grid, DockSplitNode split, bool horizontal)
    {
        if (viewModel is null)
        {
            return;
        }

        double firstSize;
        double secondSize;
        if (horizontal)
        {
            firstSize = grid.ColumnDefinitions[0].ActualWidth;
            secondSize = grid.ColumnDefinitions[2].ActualWidth;
        }
        else
        {
            firstSize = grid.RowDefinitions[0].ActualHeight;
            secondSize = grid.RowDefinitions[2].ActualHeight;
        }

        double total = firstSize + secondSize;
        if (total <= 0.0)
        {
            return;
        }

        viewModel.UpdateSplitRatio(split, firstSize / total);
    }

    private void PlaceDockedPanels()
    {
        if (viewModel is null)
        {
            return;
        }

        foreach (PaneHostEntry entry in paneHosts)
        {
            DockPanelId active = entry.Pane.ActivePanel;
            if (!entry.Pane.Panels.Contains(active))
            {
                continue;
            }

            Control control = ControlForPanel(active);
            Place(control, entry.Content, this);
        }
    }

    private void SyncFloatingWindows()
    {
        if (viewModel is null)
        {
            return;
        }

        List<DockPanelId> floating = viewModel.DockLayout.FloatingPanels;
        foreach (DockPanelId panel in floating)
        {
            if (!floatingWindows.ContainsKey(panel))
            {
                FloatingPanelWindow window = new(viewModel, panel);
                window.DockBackRequested += OnFloatDockBack;
                window.ClosedByUser += OnFloatClosedByUser;
                floatingWindows[panel] = window;
                window.Show();
            }
        }

        foreach (KeyValuePair<DockPanelId, FloatingPanelWindow> pair in floatingWindows.ToList())
        {
            if (floating.Contains(pair.Key))
            {
                Control control = ControlForPanel(pair.Key);
                Place(control, pair.Value.PanelContentHost, pair.Value);
                continue;
            }

            pair.Value.SuppressRedock = true;
            pair.Value.Close();
            floatingWindows.Remove(pair.Key);
        }
    }

    private void OnFloatDockBack(object? sender, DockPanelId panel)
    {
        if (floatingWindows.Remove(panel, out FloatingPanelWindow? window))
        {
            window.SuppressRedock = true;
            window.Close();
        }

        viewModel?.DockFloatingPanel(panel);
    }

    private void OnFloatClosedByUser(object? sender, DockPanelId panel)
    {
        floatingWindows.Remove(panel);
        viewModel?.DockFloatingPanel(panel);
    }
}
