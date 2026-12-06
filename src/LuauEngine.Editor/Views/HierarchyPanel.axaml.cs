using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Views;

// dragging an outliner row onto the top or bottom quarter of another row inserts it before or after that row,
// onto the middle of a row reparents it as the last child, and onto "Main Scene" makes it top level
public partial class HierarchyPanel : UserControl
{
    // the payload is the dragged object's id, resolved back to its node on drop
    public static readonly DataFormat<string> SceneObjectIdFormat =
        DataFormat.CreateStringApplicationFormat("LuauEngine.SceneObjectId");

    public static readonly DataFormat<string> AssetEntryFormat =
        DataFormat.CreateStringApplicationFormat("LuauEngine.AssetEntry");

    public static readonly StyledProperty<bool> ShowTitleHeaderProperty =
        AvaloniaProperty.Register<HierarchyPanel, bool>(nameof(ShowTitleHeader), defaultValue: true);

    private const double DragStartDistance = 4.0;

    private SceneNode? pressedNode;
    private Point pressedPoint;

    public bool ShowTitleHeader
    {
        get => GetValue(ShowTitleHeaderProperty);
        set => SetValue(ShowTitleHeaderProperty, value);
    }

    public HierarchyPanel()
    {
        InitializeComponent();
        TitleHeaderBorder.Bind(
            Visual.IsVisibleProperty,
            new Avalonia.Data.Binding(nameof(ShowTitleHeader)) { Source = this });
        OutlinerTree.AddHandler(PointerPressedEvent, OnTreePointerPressed, RoutingStrategies.Tunnel);
        OutlinerTree.AddHandler(PointerMovedEvent, OnTreePointerMoved, RoutingStrategies.Tunnel);
        OutlinerTree.AddHandler(PointerReleasedEvent, OnTreePointerReleased, RoutingStrategies.Tunnel);
        OutlinerTree.AddHandler(DragDrop.DragOverEvent, OnTreeDragOver);
        OutlinerTree.AddHandler(DragDrop.DragLeaveEvent, OnTreeDragLeave);
        OutlinerTree.AddHandler(DragDrop.DropEvent, OnTreeDrop);
        AddHandler(KeyDownEvent, OnPanelKeyDown, RoutingStrategies.Bubble);
    }

    private void OnTreePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        pressedNode = null;
        PointerPoint point = e.GetCurrentPoint(OutlinerTree);
        if (point.Properties.IsRightButtonPressed)
        {
            SceneNode? rightClickedNode = FindNode(e.Source);
            if (rightClickedNode is not null && DataContext is MainWindowViewModel rightClickViewModel)
            {
                rightClickViewModel.SelectedNode = rightClickedNode;
            }

            return;
        }

        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (IsSmartAddButtonSource(e.Source))
        {
            return;
        }

        SceneNode? node = FindNode(e.Source);
        if (node is null || node.IsSceneRoot)
        {
            return;
        }

        if (e.ClickCount == 2 && DataContext is MainWindowViewModel viewModel)
        {
            viewModel.SelectedNode = node;
            viewModel.FrameSelectionCommand.Execute(null);
            return;
        }

        pressedNode = node;
        pressedPoint = point.Position;
    }

    private async void OnTreePointerMoved(object? sender, PointerEventArgs e)
    {
        if (pressedNode is null)
        {
            return;
        }

        Point position = e.GetPosition(OutlinerTree);
        Vector travel = position - pressedPoint;
        if (Math.Abs(travel.X) < DragStartDistance && Math.Abs(travel.Y) < DragStartDistance)
        {
            return;
        }

        SceneObject draggedObject = pressedNode.RequireSceneObject();
        pressedNode = null;
        string objectIdText = draggedObject.Id.Value.ToString("D");
        DataTransfer data = new();
        data.Add(DataTransferItem.Create(SceneObjectIdFormat, objectIdText));
        await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Move);
    }

    private void OnTreePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        pressedNode = null;
    }

    private async void OnCopyNodeNameClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel || viewModel.SelectedNode is null)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.Clipboard is not null)
        {
            await topLevel.Clipboard.SetTextAsync(viewModel.SelectedNode.Name);
        }
    }

    private async void OnCopyNodeIdClicked(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel || viewModel.SelectedNode?.SceneObject is null)
        {
            return;
        }

        TopLevel? topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.Clipboard is not null)
        {
            await topLevel.Clipboard.SetTextAsync(viewModel.SelectedNode.SceneObject.Id.Value.ToString("D"));
        }
    }

    private void OnExpandAllClicked(object? sender, RoutedEventArgs e)
    {
        SetExpansionRecursive(OutlinerTree, expanded: true);
    }

    private void OnCollapseAllClicked(object? sender, RoutedEventArgs e)
    {
        SetExpansionRecursive(OutlinerTree, expanded: false);
    }

    private static void SetExpansionRecursive(Control control, bool expanded)
    {
        foreach (Control child in control.GetVisualChildren().OfType<Control>())
        {
            if (child is TreeViewItem item)
            {
                item.IsExpanded = expanded;
            }

            SetExpansionRecursive(child, expanded);
        }
    }

    private void OnTreeDragOver(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.Contains(AssetEntryFormat))
        {
            e.DragEffects = FindNode(e.Source) is not null ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            return;
        }

        OutlinerDropTarget? target = FindDropTarget(e);
        if (target is null)
        {
            HideDropIndicator();
            e.DragEffects = DragDropEffects.None;
        }
        else
        {
            ShowDropIndicator(target);
            e.DragEffects = DragDropEffects.Move;
        }

        e.Handled = true;
    }

    private void OnTreeDragLeave(object? sender, DragEventArgs e)
    {
        HideDropIndicator();
    }

    private void OnTreeDrop(object? sender, DragEventArgs e)
    {
        HideDropIndicator();
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        string? assetPath = e.DataTransfer.TryGetValue(AssetEntryFormat);
        if (assetPath is not null)
        {
            SceneNode? targetNode = FindNode(e.Source) ?? viewModel.RootNodes.FirstOrDefault();
            AssetBrowserEntry? entry = viewModel.FindAssetBrowserEntry(assetPath);
            if (targetNode is not null && entry is not null)
            {
                viewModel.ApplyDroppedAssetToNode(targetNode, entry);
            }

            e.Handled = true;
            return;
        }

        OutlinerDropTarget? target = FindDropTarget(e);
        if (target is null)
        {
            return;
        }

        viewModel.DropNode(target.DraggedNode, target.TargetNode, target.Zone);
        e.Handled = true;
    }

    private SceneNode? FindDraggedNode(DragEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return null;
        }

        string? objectIdText = e.DataTransfer.TryGetValue(SceneObjectIdFormat);
        if (objectIdText is null || !Guid.TryParseExact(objectIdText, "D", out Guid objectId))
        {
            return null;
        }

        return viewModel.FindSceneNode(objectId);
    }

    // every element inside an outliner row inherits that row's SceneNode as its data context
    private static SceneNode? FindNode(object? source)
    {
        if (source is StyledElement element)
        {
            return element.DataContext as SceneNode;
        }

        return null;
    }
}
