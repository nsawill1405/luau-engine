using LuauEngine.Rendering;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class TextLayoutTests
{
    [Fact]
    public void WidthGrowsWithMoreText()
    {
        TextLayout.TextMeasure shortText = TextLayout.Measure("HU", 24);
        TextLayout.TextMeasure longText = TextLayout.Measure("HUD 123", 24);

        Assert.True(longText.Width > shortText.Width);
    }

    [Fact]
    public void WidthGrowsWithPixelSize()
    {
        TextLayout.TextMeasure small = TextLayout.Measure("same", 12);
        TextLayout.TextMeasure large = TextLayout.Measure("same", 48);

        Assert.True(large.Width > small.Width * 2f);
    }

    [Fact]
    public void NewlineAddsOneLineHeight()
    {
        TextLayout.TextMeasure oneLine = TextLayout.Measure("ab", 24);
        TextLayout.TextMeasure twoLines = TextLayout.Measure("ab\ncd", 24);

        Assert.True(
            twoLines.Height > oneLine.Height * 1.5f,
            "two lines are much taller: " + twoLines.Height + " vs " + oneLine.Height);
        Assert.Equal(2, LineCount(twoLines.Height, oneLine.Height));
    }

    [Fact]
    public void UnknownCharacterMeasuresLikeQuestionMark()
    {
        TextLayout.TextMeasure unknown = TextLayout.Measure("\u2603", 24);
        TextLayout.TextMeasure question = TextLayout.Measure("?", 24);

        Assert.Equal(question.Width, unknown.Width, 3);
    }

    [Fact]
    public void LayoutPositionsGlyphsLeftToRight()
    {
        IReadOnlyList<TextGlyph> glyphs = TextLayout.Layout("HH", 24);

        Assert.Equal(2, glyphs.Count);
        Assert.True(glyphs[1].X > glyphs[0].X);
        Assert.Equal(glyphs[0].Y, glyphs[1].Y);
    }

    [Fact]
    public void LayoutNewlineStartsNextLineBelow()
    {
        IReadOnlyList<TextGlyph> glyphs = TextLayout.Layout("H\nH", 24);

        Assert.Equal(2, glyphs.Count);
        Assert.True(glyphs[1].Y > glyphs[0].Y);
        Assert.True(glyphs[1].X < glyphs[0].X + 1f, "second line starts near x zero");
    }

    [Fact]
    public void GlyphUvsStayInsideTheAtlas()
    {
        foreach (TextGlyph glyph in TextLayout.Layout("ABCxyz09!?", 32))
        {
            Assert.InRange(glyph.U0, 0f, 1f);
            Assert.InRange(glyph.U1, 0f, 1f);
            Assert.InRange(glyph.V0, 0f, 1f);
            Assert.InRange(glyph.V1, 0f, 1f);
            Assert.True(glyph.U1 > glyph.U0);
            // v runs opposite the quad's down direction because the overlay shader flips v;
            // the mirror is what makes the shader's flip sample the right atlas rows
            Assert.True(glyph.V0 > glyph.V1);
        }
    }

    [Fact]
    public void ExtremePixelSizesClampToTheCacheRange()
    {
        TextLayout.TextMeasure tiny = TextLayout.Measure("abc", 1);
        TextLayout.TextMeasure huge = TextLayout.Measure("abc", 9999);

        Assert.True(tiny.Width > 0f);
        Assert.True(huge.Width > tiny.Width);
    }

    private static int LineCount(float totalHeight, float lineHeight)
    {
        return (int)MathF.Round(totalHeight / lineHeight);
    }
}
