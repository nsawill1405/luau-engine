using LuauEngine.Rendering;

namespace LuauEngine.Gameplay;

// resolves reference-pixel hud elements (1280x720 space, anchored) into final framebuffer pixels.
// scale comes from the framebuffer height only, so the hud keeps its aspect on wide windows.
public static class HudLayout
{
    public const float ReferenceWidth = 1280f;
    public const float ReferenceHeight = 720f;

    public static RenderOverlay Resolve(HudFrame hud, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(hud);
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        float scale = height / ReferenceHeight;
        List<OverlayElement> elements = new();
        foreach (object element in hud.Elements)
        {
            if (element is HudRect rect)
            {
                float scaledWidth = rect.Width * scale;
                float scaledHeight = rect.Height * scale;
                (float x, float y) = Place(
                    rect.Anchor, rect.X, rect.Y, scaledWidth, scaledHeight, width, height, scale);
                elements.Add(new OverlayRect(x, y, scaledWidth, scaledHeight, rect.Color));
            }
            else if (element is HudText text)
            {
                int pixelSize = ScalePixelSize(text.Size, scale);
                TextLayout.TextMeasure measure = TextLayout.Measure(text.Text, pixelSize);
                (float x, float y) = Place(
                    text.Anchor, text.X, text.Y, measure.Width, measure.Height, width, height, scale);
                elements.Add(new OverlayText(text.Text, x, y, pixelSize, text.Color));
            }
        }

        return new RenderOverlay(elements);
    }

    // pixel sizes scale with the frame and round to the integer atlas sizes the renderer caches
    internal static int ScalePixelSize(float referenceSize, float scale)
    {
        float scaled = referenceSize * scale;
        return Math.Max(1, (int)MathF.Round(scaled));
    }

    // anchor column picks the horizontal alignment, anchor row the vertical one; offsets are inward
    private static (float X, float Y) Place(
        HudAnchor anchor,
        float referenceX,
        float referenceY,
        float elementWidth,
        float elementHeight,
        int width,
        int height,
        float scale)
    {
        bool rightColumn = anchor is HudAnchor.TopRight or HudAnchor.Right or HudAnchor.BottomRight;
        bool centerColumn = anchor is HudAnchor.Top or HudAnchor.Center or HudAnchor.Bottom;
        bool bottomRow = anchor is HudAnchor.BottomLeft or HudAnchor.Bottom or HudAnchor.BottomRight;
        bool middleRow = anchor is HudAnchor.Left or HudAnchor.Center or HudAnchor.Right;

        float x;
        if (rightColumn)
        {
            x = width - (referenceX * scale) - elementWidth;
        }
        else if (centerColumn)
        {
            x = (width / 2f) + (referenceX * scale) - (elementWidth / 2f);
        }
        else
        {
            x = referenceX * scale;
        }

        float y;
        if (bottomRow)
        {
            y = height - (referenceY * scale) - elementHeight;
        }
        else if (middleRow)
        {
            y = (height / 2f) + (referenceY * scale) - (elementHeight / 2f);
        }
        else
        {
            y = referenceY * scale;
        }

        return (x, y);
    }
}
