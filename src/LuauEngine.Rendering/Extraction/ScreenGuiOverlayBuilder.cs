using LuauEngine.Scene;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Rendering;

// converts resolved ScreenGui / GuiElement scene hierarchies into renderer overlay primitives
public static class ScreenGuiOverlayBuilder
{
    public static RenderOverlay Build(EcsWorld world, int width, int height)
    {
        IReadOnlyList<ResolvedGuiElement> resolved = ScreenGuiLayout.Resolve(world, width, height);
        if (resolved.Count == 0)
        {
            return RenderOverlay.Empty;
        }

        List<OverlayElement> elements = new();
        foreach (ResolvedGuiElement item in resolved)
        {
            AppendElement(elements, item);
        }

        return elements.Count == 0 ? RenderOverlay.Empty : new RenderOverlay(elements);
    }

    private static void AppendElement(List<OverlayElement> output, ResolvedGuiElement item)
    {
        GuiElementComponent component = item.Element;
        ScreenGuiRect rect = item.Bounds;

        if (rect.Width > 0f && rect.Height > 0f && component.BackgroundOpacity > 0.0)
        {
            Vector4Color background = ToColor(component.BackgroundColor, (float)component.BackgroundOpacity);
            output.Add(new OverlayRect(rect.X, rect.Y, rect.Width, rect.Height, background));
        }

        if (component.Kind == GuiElementKind.ProgressBar && rect.Width > 0f && rect.Height > 0f)
        {
            float progress = (float)Math.Clamp(component.Progress, 0.0, 1.0);
            float padding = Math.Max(0f, (float)component.BorderThickness * item.Scale);
            float innerWidth = Math.Max(0f, rect.Width - (padding * 2f)) * progress;
            float innerHeight = Math.Max(0f, rect.Height - (padding * 2f));
            if (innerWidth > 0f && innerHeight > 0f)
            {
                Vector4Color fill = ToColor(component.FillColor, 1f);
                output.Add(new OverlayRect(rect.X + padding, rect.Y + padding, innerWidth, innerHeight, fill));
            }
        }

        if (component.BorderThickness > 0.0 && rect.Width > 0f && rect.Height > 0f)
        {
            float thickness = Math.Max(1f, (float)component.BorderThickness * item.Scale);
            Vector4Color border = ToColor(component.BorderColor, 1f);
            AppendBorder(output, rect, thickness, border);
        }

        if (!string.IsNullOrEmpty(component.Text))
        {
            int pixelSize = Math.Max(1, (int)MathF.Round((float)component.FontSize * item.Scale));
            TextLayout.TextMeasure measure = TextLayout.Measure(component.Text, pixelSize);
            float textX = rect.X + ((rect.Width - measure.Width) * 0.5f);
            float textY = rect.Y + ((rect.Height - measure.Height) * 0.5f);
            Vector4Color textColor = ToColor(component.TextColor, 1f);
            output.Add(new OverlayText(component.Text, textX, textY, pixelSize, textColor));
        }
    }

    private static void AppendBorder(
        List<OverlayElement> output,
        ScreenGuiRect rect,
        float thickness,
        Vector4Color color)
    {
        float clamped = Math.Min(thickness, Math.Min(rect.Width * 0.5f, rect.Height * 0.5f));
        if (clamped <= 0f)
        {
            return;
        }

        output.Add(new OverlayRect(rect.X, rect.Y, rect.Width, clamped, color));
        output.Add(new OverlayRect(rect.X, rect.Bottom - clamped, rect.Width, clamped, color));
        float innerHeight = Math.Max(0f, rect.Height - (clamped * 2f));
        if (innerHeight > 0f)
        {
            output.Add(new OverlayRect(rect.X, rect.Y + clamped, clamped, innerHeight, color));
            output.Add(new OverlayRect(rect.Right - clamped, rect.Y + clamped, clamped, innerHeight, color));
        }
    }

    private static Vector4Color ToColor(string? hex, float alpha)
    {
        float clampedAlpha = Math.Clamp(alpha, 0f, 1f);
        if (HexColor.TryParse(hex, out NumericsVector3 rgb))
        {
            return new Vector4Color(rgb.X, rgb.Y, rgb.Z, clampedAlpha);
        }

        return new Vector4Color(1f, 1f, 1f, clampedAlpha);
    }
}
