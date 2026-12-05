using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using LuauEngine.Rendering;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Views;

// interactive 2D ScreenGui design overlay: selection border, 8 resize handles, anchor line, and pixel readout.
// hit-testing and drag/resize math live in ViewportPanel.ScreenGuiDrag.cs.
public partial class ViewportPanel
{
    private const double GuiHandleSize = 8.0;
    private const double GuiHandleHitRadius = 7.0;

    // 0=NW, 1=N, 2=NE, 3=E, 4=SE, 5=S, 6=SW, 7=W
    private static readonly (double Fx, double Fy)[] GuiHandleFractions =
    {
        (0.0, 0.0), (0.5, 0.0), (1.0, 0.0),
        (1.0, 0.5), (1.0, 1.0), (0.5, 1.0),
        (0.0, 1.0), (0.0, 0.5),
    };

    private static readonly IBrush GuiSelectionStroke = new SolidColorBrush(Color.Parse("#38BDF8"));
    private static readonly IBrush GuiSelectionFill = new SolidColorBrush(Color.Parse("#1438BDF8"));
    private static readonly IBrush GuiHandleFill = Brushes.White;
    private static readonly IBrush GuiAnchorStroke = new SolidColorBrush(Color.Parse("#F59E0B"));
    private static readonly IBrush GuiBadgeBg = new SolidColorBrush(Color.Parse("#DD191A1F"));

    private Rectangle? guiSelectionRect;
    private readonly Rectangle[] guiResizeHandles = new Rectangle[8];
    private Line? guiAnchorLine;
    private Ellipse? guiAnchorDot;
    private Border? guiReadoutBadge;
    private TextBlock? guiReadoutText;
    private bool guiOverlayReady;

    private void InitialiseScreenGuiOverlay()
    {
        guiSelectionRect = new Rectangle
        {
            Stroke = GuiSelectionStroke,
            StrokeThickness = 1.6,
            Fill = GuiSelectionFill,
            IsHitTestVisible = false,
            IsVisible = false,
        };
        GizmoOverlay.Children.Add(guiSelectionRect);

        guiAnchorLine = new Line
        {
            Stroke = GuiAnchorStroke,
            StrokeThickness = 1.1,
            StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 3 },
            IsHitTestVisible = false,
            IsVisible = false,
        };
        GizmoOverlay.Children.Add(guiAnchorLine);

        guiAnchorDot = new Ellipse
        {
            Width = 8,
            Height = 8,
            Fill = GuiAnchorStroke,
            Stroke = HandleOutlineBrush,
            StrokeThickness = 1.0,
            IsHitTestVisible = false,
            IsVisible = false,
        };
        GizmoOverlay.Children.Add(guiAnchorDot);

        for (int index = 0; index < guiResizeHandles.Length; index += 1)
        {
            guiResizeHandles[index] = new Rectangle
            {
                Width = GuiHandleSize,
                Height = GuiHandleSize,
                RadiusX = 1.5,
                RadiusY = 1.5,
                Fill = GuiHandleFill,
                Stroke = GuiSelectionStroke,
                StrokeThickness = 1.4,
                IsHitTestVisible = false,
                IsVisible = false,
            };
            GizmoOverlay.Children.Add(guiResizeHandles[index]);
        }

        guiReadoutText = new TextBlock
        {
            FontSize = 10.5,
            Foreground = Brushes.White,
            FontFamily = FontFamily.Parse("JetBrains Mono, Menlo, monospace"),
        };
        guiReadoutBadge = new Border
        {
            Background = GuiBadgeBg,
            BorderBrush = GuiSelectionStroke,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 2),
            Child = guiReadoutText,
            IsHitTestVisible = false,
            IsVisible = false,
        };
        GizmoOverlay.Children.Add(guiReadoutBadge);
        guiOverlayReady = true;
    }

    private void UpdateScreenGuiOverlay()
    {
        if (!guiOverlayReady)
        {
            return;
        }

        ResolvedGuiElement? selected = ResolveSelectedGuiElement();
        if (selected is null)
        {
            HideScreenGuiOverlay();
            return;
        }

        ScreenGuiRect rect = selected.Bounds;
        Canvas.SetLeft(guiSelectionRect!, rect.X);
        Canvas.SetTop(guiSelectionRect!, rect.Y);
        guiSelectionRect!.Width = Math.Max(1.0, rect.Width);
        guiSelectionRect.Height = Math.Max(1.0, rect.Height);
        guiSelectionRect.IsVisible = true;

        (float anchorX, float anchorY) = ScreenGuiLayout.AnchorPointInContainer(
            selected.Element.Anchor,
            selected.ParentBounds);
        guiAnchorLine!.StartPoint = new Point(anchorX, anchorY);
        guiAnchorLine.EndPoint = new Point(rect.X + (rect.Width * 0.5), rect.Y + (rect.Height * 0.5));
        guiAnchorLine.IsVisible = true;

        Canvas.SetLeft(guiAnchorDot!, anchorX - 4.0);
        Canvas.SetTop(guiAnchorDot!, anchorY - 4.0);
        guiAnchorDot!.IsVisible = true;

        for (int index = 0; index < guiResizeHandles.Length; index += 1)
        {
            (double fx, double fy) = GuiHandleFractions[index];
            double hx = rect.X + (rect.Width * fx) - (GuiHandleSize * 0.5);
            double hy = rect.Y + (rect.Height * fy) - (GuiHandleSize * 0.5);
            Canvas.SetLeft(guiResizeHandles[index], hx);
            Canvas.SetTop(guiResizeHandles[index], hy);
            guiResizeHandles[index].IsVisible = true;
        }

        GuiElementComponent element = selected.Element;
        guiReadoutText!.Text = string.Format(
            CultureInfo.InvariantCulture,
            "{0}  ({1:0}, {2:0})  {3:0}x{4:0}",
            element.Anchor,
            element.Position.X,
            element.Position.Y,
            element.Size.X,
            element.Size.Y);
        double badgeTop = rect.Y > 24.0 ? rect.Y - 24.0 : rect.Bottom + 6.0;
        Canvas.SetLeft(guiReadoutBadge!, Math.Max(6.0, rect.X));
        Canvas.SetTop(guiReadoutBadge!, badgeTop);
        guiReadoutBadge!.IsVisible = true;
    }

    private void HideScreenGuiOverlay()
    {
        if (guiSelectionRect is not null)
        {
            guiSelectionRect.IsVisible = false;
        }

        if (guiAnchorLine is not null)
        {
            guiAnchorLine.IsVisible = false;
        }

        if (guiAnchorDot is not null)
        {
            guiAnchorDot.IsVisible = false;
        }

        if (guiReadoutBadge is not null)
        {
            guiReadoutBadge.IsVisible = false;
        }

        for (int index = 0; index < guiResizeHandles.Length; index += 1)
        {
            if (guiResizeHandles[index] is not null)
            {
                guiResizeHandles[index].IsVisible = false;
            }
        }
    }

    private ResolvedGuiElement? ResolveSelectedGuiElement()
    {
        if (viewModel is null
            || !viewModel.CanEditScene
            || viewModel.IsPlaying
            || !viewModel.ShowScreenGuiPreview
            || Bounds.Width <= 0.0
            || Bounds.Height <= 0.0)
        {
            return null;
        }

        SceneObject? selected = viewModel.SelectedNode?.SceneObject;
        if (selected is null || selected.GetComponent<GuiElementComponent>() is null)
        {
            return null;
        }

        IReadOnlyList<ResolvedGuiElement> all = ScreenGuiLayout.Resolve(
            viewModel.Document,
            (int)Math.Round(Bounds.Width),
            (int)Math.Round(Bounds.Height));
        foreach (ResolvedGuiElement item in all)
        {
            if (item.SceneObjectId == selected.Id)
            {
                return item;
            }
        }

        return null;
    }
}
