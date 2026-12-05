using System.Collections.Concurrent;
using LuauEngine.Assets;
using StbTrueTypeSharp;

namespace LuauEngine.Rendering;

// a baked glyph bitmap for one pixel size of the bundled Inter font, covering printable ASCII.
// pure CPU: the texture upload happens later through the normal texture cache. unknown glyphs are
// laid out as '?'. one white texel is not needed here; rects use the shared white texture instead.
internal sealed class FontAtlas
{
    public const int FirstChar = 32;
    public const int CharCount = 95;
    public const int MinimumPixelSize = 8;
    public const int MaximumPixelSize = 160;
    public const int UnknownChar = '?';

    private const int AtlasWidth = 512;

    private static readonly ConcurrentDictionary<int, FontAtlas> Cache = new();
    private static byte[]? fontBytes;

    private readonly StbTrueType.stbtt_bakedchar[] glyphs;

    private FontAtlas(int pixelSize, byte[] pixels, int height, StbTrueType.stbtt_bakedchar[] glyphs, float lineHeight)
    {
        PixelSize = pixelSize;
        LineHeight = lineHeight;
        this.glyphs = glyphs;

        // stb bakes single-channel alpha; the shader multiplies base colour by the texture, so expand to white rgba
        byte[] rgba = new byte[AtlasWidth * height * 4];
        for (int index = 0; index < AtlasWidth * height; index++)
        {
            int target = index * 4;
            rgba[target] = 255;
            rgba[target + 1] = 255;
            rgba[target + 2] = 255;
            rgba[target + 3] = pixels[index];
        }

        Texture = new TextureData(AtlasWidth, height, rgba);
    }

    public int PixelSize { get; }

    public float LineHeight { get; }

    public TextureData Texture { get; }

    public static FontAtlas Get(int pixelSize)
    {
        int clamped = Math.Clamp(pixelSize, MinimumPixelSize, MaximumPixelSize);
        return Cache.GetOrAdd(clamped, size => Bake(size, LoadFontBytes()));
    }

    // advance, offsets and uv for one character; unknown characters come back as '?'
    public GlyphInfo GlyphFor(char character)
    {
        int index = character - FirstChar;
        if (index < 0 || index >= CharCount)
        {
            index = UnknownChar - FirstChar;
        }

        StbTrueType.stbtt_bakedchar glyph = glyphs[index];
        // the shared overlay shader flips v because sprite uvs are bottom-up; stb bakes rows top-down,
        // so mirror the v range here and the shader flip cancels back out
        float v0 = 1f - (glyph.y0 / (float)Texture.Height);
        float v1 = 1f - (glyph.y1 / (float)Texture.Height);
        return new GlyphInfo(
            glyph.xadvance,
            glyph.xoff,
            glyph.yoff,
            glyph.x1 - glyph.x0,
            glyph.y1 - glyph.y0,
            glyph.x0 / (float)AtlasWidth,
            v0,
            glyph.x1 / (float)AtlasWidth,
            v1);
    }

    private static FontAtlas Bake(int pixelSize, byte[] font)
    {
        int atlasHeight = Math.Clamp(pixelSize * 8, 64, 1024);
        byte[] pixels = new byte[AtlasWidth * atlasHeight];
        StbTrueType.stbtt_bakedchar[] glyphs = new StbTrueType.stbtt_bakedchar[CharCount];
        StbTrueType.stbtt_BakeFontBitmap(
            font, 0, pixelSize, pixels, AtlasWidth, atlasHeight, FirstChar, CharCount, glyphs);

        float lineHeight = pixelSize;
        unsafe
        {
            fixed (byte* fontPointer = font)
            {
                StbTrueType.stbtt_fontinfo info = new();
                if (StbTrueType.stbtt_InitFont(info, fontPointer, 0) != 0)
                {
                    int ascent = 0;
                    int descent = 0;
                    int lineGap = 0;
                    StbTrueType.stbtt_GetFontVMetrics(info, &ascent, &descent, &lineGap);
                    float scale = StbTrueType.stbtt_ScaleForPixelHeight(info, pixelSize);
                    lineHeight = (ascent - descent + lineGap) * scale;
                }
            }
        }

        return new FontAtlas(pixelSize, pixels, atlasHeight, glyphs, lineHeight);
    }

    private static byte[] LoadFontBytes()
    {
        if (fontBytes is not null)
        {
            return fontBytes;
        }

        var assembly = typeof(FontAtlas).Assembly;
        using Stream stream = assembly.GetManifestResourceStream("LuauEngine.Rendering.Text.Inter-Regular.ttf")
            ?? throw new InvalidOperationException("The bundled Inter font resource is missing.");
        using MemoryStream memory = new();
        stream.CopyTo(memory);
        fontBytes = memory.ToArray();
        return fontBytes;
    }

    internal readonly record struct GlyphInfo(
        float Advance,
        float OffsetX,
        float OffsetY,
        float Width,
        float Height,
        float U0,
        float V0,
        float U1,
        float V1);
}
