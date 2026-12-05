namespace LuauEngine.Rendering;

// one positioned glyph in text-block space: x/y is the quad's top-left relative to the block's top-left,
// with the uv rect inside the pixel size's atlas
public readonly record struct TextGlyph(
    float X,
    float Y,
    float Width,
    float Height,
    float U0,
    float V0,
    float U1,
    float V1);

// pure cpu text layout against the baked font atlases: lines split on '\n', advance per glyph,
// line height from the font metrics. unknown glyphs use '?', which FontAtlas already guarantees.
public static class TextLayout
{
    public static TextMeasure Measure(string text, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(text);
        FontAtlas atlas = FontAtlas.Get(pixelSize);
        float widest = 0f;
        float x = 0f;
        int lines = 1;
        foreach (char character in text)
        {
            if (character == '\n')
            {
                widest = Math.Max(widest, x);
                x = 0f;
                lines++;
                continue;
            }

            x += atlas.GlyphFor(character).Advance;
        }

        widest = Math.Max(widest, x);
        return new TextMeasure(widest, lines * atlas.LineHeight);
    }

    public static IReadOnlyList<TextGlyph> Layout(string text, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(text);
        FontAtlas atlas = FontAtlas.Get(pixelSize);
        List<TextGlyph> glyphs = new(text.Length);
        float x = 0f;
        float y = 0f;
        foreach (char character in text)
        {
            if (character == '\n')
            {
                x = 0f;
                y += atlas.LineHeight;
                continue;
            }

            FontAtlas.GlyphInfo glyph = atlas.GlyphFor(character);
            // stb y offsets are relative to the baseline; the first line's baseline sits one ascent down
            float topX = x + glyph.OffsetX;
            float topY = y + glyph.OffsetY + atlas.PixelSize;
            if (glyph.Width > 0f && glyph.Height > 0f)
            {
                glyphs.Add(new TextGlyph(
                    topX,
                    topY,
                    glyph.Width,
                    glyph.Height,
                    glyph.U0,
                    glyph.V0,
                    glyph.U1,
                    glyph.V1));
            }

            x += glyph.Advance;
        }

        return glyphs;
    }

    public readonly record struct TextMeasure(float Width, float Height);
}
