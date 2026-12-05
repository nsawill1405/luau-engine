using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;

namespace LuauEngine.Editor.Views;

// works out which row and which part of it a drag is over, and draws the matching drop feedback
public partial class HierarchyPanel
{
    // the Fluent TreeViewItem template names its header row this; it spans the full row width and height
    private const string RowPartName = "PART_LayoutRoot";
    private const double DropLineThickness = 2.0;

    private sealed record OutlinerDropTarget(
        SceneNode DraggedNode,
        SceneNode TargetNode,
        OutlinerDropZone Zone,
        Control Row);

    private OutlinerDropTarget? FindDropTarget(DragEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return null;
        }

        SceneNode? draggedNode = FindDraggedNode(e);
        Control? row = FindRow(e.Source);
        SceneNode? targetNode = row?.DataContext as SceneNode;
        if (draggedNode is null || row is null || targetNode is null)
        {
            return null;
        }

        if (!viewModel.CanDropNode(draggedNode, targetNode))
        {
            return null;
        }

        OutlinerDropZone zone = OutlinerDropZone.Into;
        if (!targetNode.IsSceneRoot && row.Bounds.Height > 0.0)
        {
            double fraction = e.GetPosition(row).Y / row.Bounds.Height;
            zone = OutlinerDropZones.FromRowFraction(fraction);
        }

        return new OutlinerDropTarget(draggedNode, targetNode, zone, row);
    }

    private void ShowDropIndicator(OutlinerDropTarget target)
    {
        Point? rowOrigin = target.Row.TranslatePoint(new Point(0.0, 0.0), DropIndicatorLayer);
        if (rowOrigin is null)
        {
            HideDropIndicator();
            return;
        }

        Size rowSize = target.Row.Bounds.Size;
        if (target.Zone == OutlinerDropZone.Into)
        {
            DropLine.IsVisible = false;
            DropBox.Width = rowSize.Width;
            DropBox.Height = rowSize.Height;
            Canvas.SetLeft(DropBox, rowOrigin.Value.X);
            Canvas.SetTop(DropBox, rowOrigin.Value.Y);
            DropBox.IsVisible = true;
            return;
        }

        // the line sits centred on the row's top or bottom edge
        double edgeY = target.Zone == OutlinerDropZone.Before ? rowOrigin.Value.Y : rowOrigin.Value.Y + rowSize.Height;
        DropBox.IsVisible = false;
        DropLine.Width = rowSize.Width;
        Canvas.SetLeft(DropLine, rowOrigin.Value.X);
        Canvas.SetTop(DropLine, edgeY - DropLineThickness / 2.0);
        DropLine.IsVisible = true;
    }

    private void HideDropIndicator()
    {
        DropLine.IsVisible = false;
        DropBox.IsVisible = false;
    }

    private static Control? FindRow(object? source)
    {
        if (source is not Visual visual)
        {
            return null;
        }

        foreach (Visual candidate in visual.GetSelfAndVisualAncestors())
        {
            if (candidate is Control control && control.Name == RowPartName)
            {
                return control;
            }

            if (candidate is TreeView)
            {
                return null;
            }
        }

        return null;
    }
}
