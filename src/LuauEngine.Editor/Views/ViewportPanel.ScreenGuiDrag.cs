using Avalonia;
using LuauEngine.Editor.Core.Models;
using LuauEngine.Rendering;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Views;

// hit-testing and drag/resize math for interactive 2D ScreenGui design in the viewport
public partial class ViewportPanel
{
    private SceneNode? guiDragNode;
    private int guiDragHandle = -1;
    private Point guiDragStartPoint;
    private Vector2 guiDragStartPosition;
    private Vector2 guiDragStartSize;
    private GuiAnchor guiDragAnchor;
    private float guiDragScale = 1f;

    public Point? GetSelectedGuiHandlePoint(int handleIndex)
    {
        ResolvedGuiElement? selected = ResolveSelectedGuiElement();
        if (selected is null || handleIndex < 0 || handleIndex >= GuiHandleFractions.Length)
        {
            return null;
        }

        (double fx, double fy) = GuiHandleFractions[handleIndex];
        ScreenGuiRect rect = selected.Bounds;
        return new Point(rect.X + (rect.Width * fx), rect.Y + (rect.Height * fy));
    }

    public Point? GetSelectedGuiCenterPoint()
    {
        ResolvedGuiElement? selected = ResolveSelectedGuiElement();
        if (selected is null)
        {
            return null;
        }

        ScreenGuiRect rect = selected.Bounds;
        return new Point(rect.X + (rect.Width * 0.5), rect.Y + (rect.Height * 0.5));
    }

    private bool TryBeginScreenGuiInteraction(Point point)
    {
        if (viewModel is null || !viewModel.CanEditScene || !viewModel.ShowScreenGuiPreview)
        {
            return false;
        }

        if (Bounds.Width <= 0.0 || Bounds.Height <= 0.0)
        {
            return false;
        }

        ResolvedGuiElement? selected = ResolveSelectedGuiElement();
        if (selected is not null)
        {
            int handle = HitTestGuiResizeHandle(point, selected.Bounds);
            if (handle >= 0)
            {
                BeginGuiDrag(viewModel.SelectedNode!, selected, point, handle, ViewportDragMode.GuiResize);
                return true;
            }

            if (selected.Bounds.Contains((float)point.X, (float)point.Y))
            {
                BeginGuiDrag(viewModel.SelectedNode!, selected, point, -1, ViewportDragMode.GuiMove);
                return true;
            }
        }

        IReadOnlyList<ResolvedGuiElement> all = ScreenGuiLayout.Resolve(
            viewModel.Document,
            (int)Math.Round(Bounds.Width),
            (int)Math.Round(Bounds.Height));
        for (int index = all.Count - 1; index >= 0; index -= 1)
        {
            ResolvedGuiElement candidate = all[index];
            if (candidate.SceneObjectId is null || !candidate.Bounds.Contains((float)point.X, (float)point.Y))
            {
                continue;
            }

            SceneNode? node = viewModel.FindSceneNode(candidate.SceneObjectId.Value.Value);
            if (node is null)
            {
                continue;
            }

            viewModel.AdditionalSelection.Clear();
            viewModel.SelectedNode = node;
            BeginGuiDrag(node, candidate, point, -1, ViewportDragMode.GuiMove);
            return true;
        }

        return false;
    }

    private void BeginGuiDrag(
        SceneNode node,
        ResolvedGuiElement resolved,
        Point startPoint,
        int handle,
        ViewportDragMode mode)
    {
        guiDragNode = node;
        guiDragHandle = handle;
        guiDragStartPoint = startPoint;
        guiDragStartPosition = resolved.Element.Position;
        guiDragStartSize = resolved.Element.Size;
        guiDragAnchor = resolved.Element.Anchor;
        guiDragScale = Math.Max(resolved.Scale, 0.01f);
        dragMode = mode;
        UpdateScreenGuiOverlay();
    }

    private void ApplyScreenGuiDrag(Point point)
    {
        if (viewModel is null || guiDragNode is null)
        {
            return;
        }

        double dxRef = (point.X - guiDragStartPoint.X) / guiDragScale;
        double dyRef = (point.Y - guiDragStartPoint.Y) / guiDragScale;

        bool rightAnchor = guiDragAnchor is GuiAnchor.TopRight or GuiAnchor.Right or GuiAnchor.BottomRight;
        bool bottomAnchor = guiDragAnchor is GuiAnchor.BottomLeft or GuiAnchor.Bottom or GuiAnchor.BottomRight;
        double posSignX = rightAnchor ? -1.0 : 1.0;
        double posSignY = bottomAnchor ? -1.0 : 1.0;

        if (dragMode == ViewportDragMode.GuiMove)
        {
            double newX = guiDragStartPosition.X + (dxRef * posSignX);
            double newY = guiDragStartPosition.Y + (dyRef * posSignY);
            if (viewModel.IsSnapEnabled)
            {
                newX = Math.Round(newX / 8.0) * 8.0;
                newY = Math.Round(newY / 8.0) * 8.0;
            }

            viewModel.UpdateGuiElementLayout(guiDragNode, new Vector2(newX, newY), guiDragStartSize, "move");
            UpdateScreenGuiOverlay();
            return;
        }

        ApplyGuiResize(dxRef, dyRef, rightAnchor, bottomAnchor);
    }

    private void ApplyGuiResize(double dxRef, double dyRef, bool rightAnchor, bool bottomAnchor)
    {
        bool movesLeft = guiDragHandle is 0 or 6 or 7;
        bool movesRight = guiDragHandle is 2 or 3 or 4;
        bool movesTop = guiDragHandle is 0 or 1 or 2;
        bool movesBottom = guiDragHandle is 4 or 5 or 6;

        double newWidth = guiDragStartSize.X;
        double newHeight = guiDragStartSize.Y;
        double newX = guiDragStartPosition.X;
        double newY = guiDragStartPosition.Y;

        if (movesRight)
        {
            newWidth = Math.Max(8.0, guiDragStartSize.X + dxRef);
            if (rightAnchor)
            {
                newX = guiDragStartPosition.X - (newWidth - guiDragStartSize.X);
            }
        }
        else if (movesLeft)
        {
            newWidth = Math.Max(8.0, guiDragStartSize.X - dxRef);
            double deltaW = newWidth - guiDragStartSize.X;
            if (!rightAnchor)
            {
                newX = guiDragStartPosition.X - deltaW;
            }
        }

        if (movesBottom)
        {
            newHeight = Math.Max(8.0, guiDragStartSize.Y + dyRef);
            if (bottomAnchor)
            {
                newY = guiDragStartPosition.Y - (newHeight - guiDragStartSize.Y);
            }
        }
        else if (movesTop)
        {
            newHeight = Math.Max(8.0, guiDragStartSize.Y - dyRef);
            double deltaH = newHeight - guiDragStartSize.Y;
            if (!bottomAnchor)
            {
                newY = guiDragStartPosition.Y - deltaH;
            }
        }

        if (viewModel!.IsSnapEnabled)
        {
            newWidth = Math.Max(8.0, Math.Round(newWidth / 8.0) * 8.0);
            newHeight = Math.Max(8.0, Math.Round(newHeight / 8.0) * 8.0);
        }

        viewModel.UpdateGuiElementLayout(
            guiDragNode!,
            new Vector2(newX, newY),
            new Vector2(newWidth, newHeight),
            "resize");
        UpdateScreenGuiOverlay();
    }

    private static int HitTestGuiResizeHandle(Point point, ScreenGuiRect rect)
    {
        for (int index = 0; index < GuiHandleFractions.Length; index += 1)
        {
            (double fx, double fy) = GuiHandleFractions[index];
            double hx = rect.X + (rect.Width * fx);
            double hy = rect.Y + (rect.Height * fy);
            if (Math.Abs(point.X - hx) <= GuiHandleHitRadius && Math.Abs(point.Y - hy) <= GuiHandleHitRadius)
            {
                return index;
            }
        }

        return -1;
    }
}
