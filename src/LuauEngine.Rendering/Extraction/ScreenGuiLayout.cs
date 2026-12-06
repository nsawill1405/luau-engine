using LuauEngine.Scene;

namespace LuauEngine.Rendering;

// resolves ScreenGui and GuiElement hierarchies into framebuffer pixel rects.
// shared by the renderer, the editor's 2D UI gizmos, and runtime Luau button hit-testing.
public static partial class ScreenGuiLayout
{
    public static IReadOnlyList<ResolvedGuiElement> Resolve(EcsWorld world, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (width <= 0 || height <= 0)
        {
            return Array.Empty<ResolvedGuiElement>();
        }

        List<Entity> entities = new(world.Entities);
        entities.Sort((first, second) => first.Id.CompareTo(second.Id));

        Dictionary<Entity, List<Entity>> childrenByParent = new();
        List<Entity> roots = new();
        foreach (Entity entity in entities)
        {
            if (world.TryGetComponent(entity, out HierarchyComponent? hierarchy))
            {
                if (!childrenByParent.TryGetValue(hierarchy.Parent, out List<Entity>? list))
                {
                    list = new List<Entity>();
                    childrenByParent[hierarchy.Parent] = list;
                }

                list.Add(entity);
            }
            else
            {
                roots.Add(entity);
            }
        }

        List<ResolvedGuiElement> resolved = new();
        int order = 0;
        ScreenGuiRect viewport = new(0f, 0f, width, height);

        foreach (Entity root in roots)
        {
            WalkEntity(
                world,
                root,
                childrenByParent,
                viewport,
                height,
                activeScreenGui: null,
                parentVisible: true,
                resolved,
                ref order);
        }

        return SortByDrawOrder(resolved);
    }

    public static ScreenGuiRect ComputeRect(
        GuiAnchor anchor,
        Vector2 referencePosition,
        Vector2 referenceSize,
        ScreenGuiRect container,
        float scale)
    {
        float elementWidth = Math.Max(0f, (float)referenceSize.X * scale);
        float elementHeight = Math.Max(0f, (float)referenceSize.Y * scale);
        float offsetX = (float)referencePosition.X * scale;
        float offsetY = (float)referencePosition.Y * scale;

        bool rightColumn = anchor is GuiAnchor.TopRight or GuiAnchor.Right or GuiAnchor.BottomRight;
        bool centerColumn = anchor is GuiAnchor.Top or GuiAnchor.Center or GuiAnchor.Bottom;
        bool bottomRow = anchor is GuiAnchor.BottomLeft or GuiAnchor.Bottom or GuiAnchor.BottomRight;
        bool middleRow = anchor is GuiAnchor.Left or GuiAnchor.Center or GuiAnchor.Right;

        float x;
        if (rightColumn)
        {
            x = container.Right - offsetX - elementWidth;
        }
        else if (centerColumn)
        {
            x = container.X + (container.Width * 0.5f) + offsetX - (elementWidth * 0.5f);
        }
        else
        {
            x = container.X + offsetX;
        }

        float y;
        if (bottomRow)
        {
            y = container.Bottom - offsetY - elementHeight;
        }
        else if (middleRow)
        {
            y = container.Y + (container.Height * 0.5f) + offsetY - (elementHeight * 0.5f);
        }
        else
        {
            y = container.Y + offsetY;
        }

        return new ScreenGuiRect(x, y, elementWidth, elementHeight);
    }

    public static Vector2 ComputeReferencePosition(
        GuiAnchor anchor,
        ScreenGuiRect rect,
        ScreenGuiRect container,
        float scale)
    {
        if (scale <= 0f || !float.IsFinite(scale))
        {
            throw new ArgumentOutOfRangeException(nameof(scale), "ScreenGui scale must be finite and positive.");
        }

        bool rightColumn = anchor is GuiAnchor.TopRight or GuiAnchor.Right or GuiAnchor.BottomRight;
        bool centerColumn = anchor is GuiAnchor.Top or GuiAnchor.Center or GuiAnchor.Bottom;
        bool bottomRow = anchor is GuiAnchor.BottomLeft or GuiAnchor.Bottom or GuiAnchor.BottomRight;
        bool middleRow = anchor is GuiAnchor.Left or GuiAnchor.Center or GuiAnchor.Right;

        double x;
        if (rightColumn)
        {
            x = (container.Right - rect.Right) / scale;
        }
        else if (centerColumn)
        {
            double rectCenter = rect.X + (rect.Width * 0.5f);
            double containerCenter = container.X + (container.Width * 0.5f);
            x = (rectCenter - containerCenter) / scale;
        }
        else
        {
            x = (rect.X - container.X) / scale;
        }

        double y;
        if (bottomRow)
        {
            y = (container.Bottom - rect.Bottom) / scale;
        }
        else if (middleRow)
        {
            double rectMiddle = rect.Y + (rect.Height * 0.5f);
            double containerMiddle = container.Y + (container.Height * 0.5f);
            y = (rectMiddle - containerMiddle) / scale;
        }
        else
        {
            y = (rect.Y - container.Y) / scale;
        }

        return new Vector2(x, y);
    }

    public static (float X, float Y) AnchorPointInContainer(GuiAnchor anchor, ScreenGuiRect container)
    {
        bool rightColumn = anchor is GuiAnchor.TopRight or GuiAnchor.Right or GuiAnchor.BottomRight;
        bool centerColumn = anchor is GuiAnchor.Top or GuiAnchor.Center or GuiAnchor.Bottom;
        bool bottomRow = anchor is GuiAnchor.BottomLeft or GuiAnchor.Bottom or GuiAnchor.BottomRight;
        bool middleRow = anchor is GuiAnchor.Left or GuiAnchor.Center or GuiAnchor.Right;

        float x;
        if (rightColumn)
        {
            x = container.Right;
        }
        else if (centerColumn)
        {
            x = container.X + (container.Width * 0.5f);
        }
        else
        {
            x = container.X;
        }

        float y;
        if (bottomRow)
        {
            y = container.Bottom;
        }
        else if (middleRow)
        {
            y = container.Y + (container.Height * 0.5f);
        }
        else
        {
            y = container.Y;
        }

        return (x, y);
    }

    private static void WalkEntity(
        EcsWorld world,
        Entity entity,
        Dictionary<Entity, List<Entity>> childrenByParent,
        ScreenGuiRect parentBounds,
        float viewportHeight,
        ScreenGuiComponent? activeScreenGui,
        bool parentVisible,
        List<ResolvedGuiElement> output,
        ref int order)
    {
        ScreenGuiComponent? screenGui = activeScreenGui;
        bool visible = parentVisible;
        if (world.TryGetComponent(entity, out ScreenGuiComponent? ownScreenGui))
        {
            screenGui = ownScreenGui;
            visible = parentVisible && ownScreenGui.Enabled;
        }

        ScreenGuiRect childContainer = parentBounds;
        if (world.TryGetComponent(entity, out GuiElementComponent? element))
        {
            visible = visible && element.Visible;
            if (visible)
            {
                float scale = ComputeScale(viewportHeight, screenGui);
                ScreenGuiRect rect = ComputeRect(element.Anchor, element.Position, element.Size, parentBounds, scale);
                SceneObjectId? objectId = world.TryGetComponent(entity, out SceneObjectReferenceComponent? reference)
                    ? reference.SceneObjectId
                    : null;
                int displayOrder = screenGui?.DisplayOrder ?? 0;
                output.Add(new ResolvedGuiElement(
                    Entity: entity,
                    SceneObjectId: objectId,
                    Element: element,
                    Bounds: rect,
                    ParentBounds: parentBounds,
                    Scale: scale,
                    DisplayOrder: displayOrder,
                    DocumentOrder: order++));
                childContainer = rect;
            }
        }

        if (!visible || !childrenByParent.TryGetValue(entity, out List<Entity>? children))
        {
            return;
        }

        foreach (Entity child in children)
        {
            WalkEntity(
                world,
                child,
                childrenByParent,
                childContainer,
                viewportHeight,
                screenGui,
                visible,
                output,
                ref order);
        }
    }

    private static float ComputeScale(float viewportHeight, ScreenGuiComponent? screenGui)
    {
        double referenceHeight = screenGui is not null && screenGui.ReferenceHeight > 0.0
            ? screenGui.ReferenceHeight
            : ScreenGuiComponent.DefaultReferenceHeight;
        return viewportHeight / Math.Max((float)referenceHeight, 1f);
    }

    private static List<ResolvedGuiElement> SortByDrawOrder(List<ResolvedGuiElement> resolved)
    {
        resolved.Sort((first, second) =>
        {
            int layerCompare = first.DisplayOrder.CompareTo(second.DisplayOrder);
            if (layerCompare != 0)
            {
                return layerCompare;
            }

            int zCompare = first.Element.ZIndex.CompareTo(second.Element.ZIndex);
            if (zCompare != 0)
            {
                return zCompare;
            }

            return first.DocumentOrder.CompareTo(second.DocumentOrder);
        });
        return resolved;
    }
}
