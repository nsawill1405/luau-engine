namespace LuauEngine.Rendering;

// simple rgba tuple so overlay types stay free of rendering-library types
public readonly record struct Vector4Color(float R, float G, float B, float A)
{
    public static readonly Vector4Color White = new(1f, 1f, 1f, 1f);
}

// base type for things drawn on top of the scene, in final framebuffer pixels with the origin
// at the top-left and +y down
public abstract record OverlayElement(Vector4Color Color);

// a solid colour rectangle
public sealed record OverlayRect(float X, float Y, float Width, float Height, Vector4Color Color)
    : OverlayElement(Color);

// laid-out text; X/Y is the top-left of the text block
public sealed record OverlayText(string Text, float X, float Y, int PixelSize, Vector4Color Color)
    : OverlayElement(Color);

// everything drawn on top of the scene in one frame, in draw order
public sealed record RenderOverlay(IReadOnlyList<OverlayElement> Elements)
{
    public static readonly RenderOverlay Empty = new(Array.Empty<OverlayElement>());

    public bool IsEmpty => Elements.Count == 0;

    public static RenderOverlay Combine(RenderOverlay? first, RenderOverlay? second)
    {
        bool firstEmpty = first is null || first.IsEmpty;
        bool secondEmpty = second is null || second.IsEmpty;
        if (firstEmpty && secondEmpty)
        {
            return Empty;
        }

        if (firstEmpty)
        {
            return second!;
        }

        if (secondEmpty)
        {
            return first!;
        }

        List<OverlayElement> merged = new(first!.Elements.Count + second!.Elements.Count);
        merged.AddRange(first.Elements);
        merged.AddRange(second.Elements);
        return new RenderOverlay(merged);
    }
}
