using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using LuauEngine.Editor.Core.Layout;

namespace LuauEngine.Editor.Views;

public partial class DockWorkspaceControl
{
    private const double DragThresholdPixels = 6.0;
    private const double EdgeZoneFraction = 0.28;

    private DockPanelId? pendingDragPanel;
    private DockPanelId? draggedPanel;
    private Point dragStartPoint;
    private PaneHostEntry? dropTargetHost;
    private DockDropZone dropZone = DockDropZone.Center;

    private void OnTabPointerPressed(DockPaneNode pane, DockPanelId panel, PointerPressedEventArgs e)
    {
        if (viewModel is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        viewModel.ActivateDockTab(panel);
        pendingDragPanel = panel;
        dragStartPoint = e.GetPosition(this);
        e.Pointer.Capture(this);
    }

    private void OnWorkspacePointerMoved(object? sender, PointerEventArgs e)
    {
        if (pendingDragPanel is null && draggedPanel is null)
        {
            return;
        }

        Point position = e.GetPosition(this);
        if (draggedPanel is null)
        {
            Vector delta = position - dragStartPoint;
            if (Math.Abs(delta.X) < DragThresholdPixels && Math.Abs(delta.Y) < DragThresholdPixels)
            {
                return;
            }

            draggedPanel = pendingDragPanel;
        }

        UpdateDropTarget(position);
    }

    private void OnWorkspacePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (draggedPanel is not null && dropTargetHost is not null && viewModel is not null)
        {
            DockPanelId target = dropTargetHost.Pane.ActivePanel;
            if (target != draggedPanel.Value || dropZone != DockDropZone.Center)
            {
                viewModel.MoveDockPanel(draggedPanel.Value, target, dropZone);
            }
        }

        CancelDrag();
    }

    private void OnWorkspacePointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        CancelDrag();
    }

    private void OnWorkspaceKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && draggedPanel is not null)
        {
            CancelDrag();
            e.Handled = true;
        }
    }

    private void CancelDrag()
    {
        pendingDragPanel = null;
        draggedPanel = null;
        dropTargetHost = null;
        dropPreview.IsVisible = false;
    }

    private void UpdateDropTarget(Point position)
    {
        dropTargetHost = null;
        foreach (PaneHostEntry entry in paneHosts)
        {
            Point? origin = entry.Host.TranslatePoint(new Point(0, 0), this);
            if (origin is null)
            {
                continue;
            }

            Rect bounds = new(origin.Value, entry.Host.Bounds.Size);
            if (!bounds.Contains(position))
            {
                continue;
            }

            dropTargetHost = entry;
            dropZone = ZoneForPosition(position, bounds);
            ShowDropPreview(bounds, dropZone);
            return;
        }

        dropPreview.IsVisible = false;
    }

    private static DockDropZone ZoneForPosition(Point position, Rect bounds)
    {
        double edgeWidth = bounds.Width * EdgeZoneFraction;
        double edgeHeight = bounds.Height * EdgeZoneFraction;
        double localX = position.X - bounds.X;
        double localY = position.Y - bounds.Y;

        if (localX < edgeWidth)
        {
            return DockDropZone.Left;
        }

        if (localX > bounds.Width - edgeWidth)
        {
            return DockDropZone.Right;
        }

        if (localY < edgeHeight)
        {
            return DockDropZone.Top;
        }

        if (localY > bounds.Height - edgeHeight)
        {
            return DockDropZone.Bottom;
        }

        return DockDropZone.Center;
    }

    private void ShowDropPreview(Rect paneBounds, DockDropZone zone)
    {
        double stripWidth = paneBounds.Width * EdgeZoneFraction;
        double stripHeight = paneBounds.Height * EdgeZoneFraction;
        Rect preview = zone switch
        {
            DockDropZone.Left => new Rect(paneBounds.X, paneBounds.Y, stripWidth, paneBounds.Height),
            DockDropZone.Right => new Rect(paneBounds.Right - stripWidth, paneBounds.Y, stripWidth, paneBounds.Height),
            DockDropZone.Top => new Rect(paneBounds.X, paneBounds.Y, paneBounds.Width, stripHeight),
            DockDropZone.Bottom => new Rect(
                paneBounds.X,
                paneBounds.Bottom - stripHeight,
                paneBounds.Width,
                stripHeight),
            _ => paneBounds
        };

        dropPreview.Margin = new Thickness(preview.X, preview.Y, 0, 0);
        dropPreview.Width = preview.Width;
        dropPreview.Height = preview.Height;
        dropPreview.IsVisible = true;
    }
}
