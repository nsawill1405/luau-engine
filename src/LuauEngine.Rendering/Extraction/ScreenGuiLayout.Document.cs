using LuauEngine.Scene;

namespace LuauEngine.Rendering;

public static partial class ScreenGuiLayout
{
    public static IReadOnlyList<ResolvedGuiElement> Resolve(SceneDocument document, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (width <= 0 || height <= 0)
        {
            return Array.Empty<ResolvedGuiElement>();
        }

        List<ResolvedGuiElement> resolved = new();
        int order = 0;
        ScreenGuiRect viewport = new(0f, 0f, width, height);

        foreach (SceneObject root in document.GetChildren(null))
        {
            WalkDocumentObject(
                document,
                root,
                viewport,
                height,
                activeScreenGui: null,
                parentVisible: true,
                resolved,
                ref order);
        }

        return SortByDrawOrder(resolved);
    }

    private static void WalkDocumentObject(
        SceneDocument document,
        SceneObject sceneObject,
        ScreenGuiRect parentBounds,
        float viewportHeight,
        ScreenGuiComponent? activeScreenGui,
        bool parentVisible,
        List<ResolvedGuiElement> output,
        ref int order)
    {
        ScreenGuiComponent? screenGui = activeScreenGui;
        bool visible = parentVisible;
        ScreenGuiComponent? ownScreenGui = sceneObject.GetComponent<ScreenGuiComponent>();
        if (ownScreenGui is not null)
        {
            screenGui = ownScreenGui;
            visible = parentVisible && ownScreenGui.Enabled;
        }

        ScreenGuiRect childContainer = parentBounds;
        GuiElementComponent? element = sceneObject.GetComponent<GuiElementComponent>();
        if (element is not null)
        {
            visible = visible && element.Visible;
            if (visible)
            {
                float scale = ComputeScale(viewportHeight, screenGui);
                ScreenGuiRect rect = ComputeRect(element.Anchor, element.Position, element.Size, parentBounds, scale);
                int displayOrder = screenGui?.DisplayOrder ?? 0;
                output.Add(new ResolvedGuiElement(
                    Entity: null,
                    SceneObjectId: sceneObject.Id,
                    Element: element,
                    Bounds: rect,
                    ParentBounds: parentBounds,
                    Scale: scale,
                    DisplayOrder: displayOrder,
                    DocumentOrder: order++));
                childContainer = rect;
            }
        }

        if (!visible)
        {
            return;
        }

        foreach (SceneObject child in document.GetChildren(sceneObject.Id))
        {
            WalkDocumentObject(document, child, childContainer, viewportHeight, screenGui, visible, output, ref order);
        }
    }
}
