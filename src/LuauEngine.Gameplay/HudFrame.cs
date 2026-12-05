using LuauEngine.Rendering;

namespace LuauEngine.Gameplay;

// one solid-colour rectangle drawn by scripts this frame, in reference pixels (1280x720 space)
public sealed record HudRect(float X, float Y, float Width, float Height, Vector4Color Color, HudAnchor Anchor);

// one text block drawn by scripts this frame, in reference pixels
public sealed record HudText(string Text, float X, float Y, float Size, Vector4Color Color, HudAnchor Anchor);

// the nine anchor points of the reference frame; x/y offsets are measured inward from the point
public enum HudAnchor
{
    TopLeft,
    Top,
    TopRight,
    Left,
    Center,
    Right,
    BottomLeft,
    Bottom,
    BottomRight,
}

// everything scripts draw for one frame. cleared at the start of every update so a script that
// stops drawing leaves no stale elements behind.
public sealed class HudFrame
{
    private readonly List<HudRect> rects = new();
    private readonly List<HudText> texts = new();

    // elements in the order scripts emitted them: rects and texts interleave by emission order
    private readonly List<object> elements = new();

    public IReadOnlyList<object> Elements => elements;

    public IReadOnlyList<HudRect> Rects => rects;

    public IReadOnlyList<HudText> Texts => texts;

    public void Clear()
    {
        rects.Clear();
        texts.Clear();
        elements.Clear();
    }

    public void AddRect(HudRect rect)
    {
        rects.Add(rect);
        elements.Add(rect);
    }

    public void AddText(HudText text)
    {
        texts.Add(text);
        elements.Add(text);
    }
}
