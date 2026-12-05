using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;

namespace LuauEngine.Editor.Views;

// viewport marquee box-select rectangle drawn on GizmoOverlay
public partial class ViewportPanel
{
    private const double MarqueeMinimumDragPixels = 5.0;

    private static readonly IBrush MarqueeFillBrush = new SolidColorBrush(Color.Parse("#2A38A3FF"));
    private static readonly IBrush MarqueeStrokeBrush = new SolidColorBrush(Color.Parse("#CC38A3FF"));

    private Rectangle? marqueeBox;
    private Point marqueeStartPoint;
    private Point marqueeCurrentPoint;
    private bool marqueeAdditive;

    private void InitialiseMarquee()
    {
        marqueeBox = new Rectangle
        {
            Fill = MarqueeFillBrush,
            Stroke = MarqueeStrokeBrush,
            StrokeThickness = 1.2,
            IsHitTestVisible = false,
            IsVisible = false,
        };
        GizmoOverlay.Children.Add(marqueeBox);
    }

    private void BeginMarquee(Point startPoint, bool additive)
    {
        marqueeStartPoint = startPoint;
        marqueeCurrentPoint = startPoint;
        marqueeAdditive = additive;
        dragMode = ViewportDragMode.MarqueeSelect;
        UpdateMarqueeVisual();
    }

    private void UpdateMarquee(Point currentPoint)
    {
        marqueeCurrentPoint = currentPoint;
        UpdateMarqueeVisual();
    }

    private void FinishMarquee(Point endPoint)
    {
        marqueeCurrentPoint = endPoint;
        HideMarqueeVisual();
        if (viewModel is null)
        {
            return;
        }

        double minX = Math.Min(marqueeStartPoint.X, endPoint.X);
        double maxX = Math.Max(marqueeStartPoint.X, endPoint.X);
        double minY = Math.Min(marqueeStartPoint.Y, endPoint.Y);
        double maxY = Math.Max(marqueeStartPoint.Y, endPoint.Y);
        double width = maxX - minX;
        double height = maxY - minY;

        if (width < MarqueeMinimumDragPixels && height < MarqueeMinimumDragPixels)
        {
            viewModel.SelectAt(endPoint.X, endPoint.Y, Bounds.Width, Bounds.Height, marqueeAdditive);
            return;
        }

        viewModel.SelectNodesInScreenRect(
            minX,
            minY,
            maxX,
            maxY,
            Bounds.Width,
            Bounds.Height,
            marqueeAdditive);
    }

    private void HideMarqueeVisual()
    {
        if (marqueeBox is not null)
        {
            marqueeBox.IsVisible = false;
        }
    }

    private void UpdateMarqueeVisual()
    {
        if (marqueeBox is null)
        {
            return;
        }

        double minX = Math.Min(marqueeStartPoint.X, marqueeCurrentPoint.X);
        double minY = Math.Min(marqueeStartPoint.Y, marqueeCurrentPoint.Y);
        double width = Math.Abs(marqueeCurrentPoint.X - marqueeStartPoint.X);
        double height = Math.Abs(marqueeCurrentPoint.Y - marqueeStartPoint.Y);
        if (width < MarqueeMinimumDragPixels && height < MarqueeMinimumDragPixels)
        {
            marqueeBox.IsVisible = false;
            return;
        }

        Canvas.SetLeft(marqueeBox, minX);
        Canvas.SetTop(marqueeBox, minY);
        marqueeBox.Width = width;
        marqueeBox.Height = height;
        marqueeBox.IsVisible = true;
    }
}
