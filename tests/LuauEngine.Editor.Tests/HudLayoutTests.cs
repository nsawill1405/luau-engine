using LuauEngine.Gameplay;
using LuauEngine.Rendering;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class HudLayoutTests
{
    private const int Width = 1280;
    private const int Height = 720;
    private static readonly Vector4Color White = Vector4Color.White;

    [Fact]
    public void TopLeftIsUnscaledAtReferenceSize()
    {
        HudFrame hud = new();
        hud.AddRect(new HudRect(10f, 20f, 100f, 50f, White, HudAnchor.TopLeft));

        RenderOverlay overlay = HudLayout.Resolve(hud, Width, Height);

        OverlayRect rect = Assert.IsType<OverlayRect>(Assert.Single(overlay.Elements));
        Assert.Equal(10f, rect.X);
        Assert.Equal(20f, rect.Y);
        Assert.Equal(100f, rect.Width);
        Assert.Equal(50f, rect.Height);
    }

    [Fact]
    public void ScalesWithFramebufferHeight()
    {
        HudFrame hud = new();
        hud.AddRect(new HudRect(10f, 20f, 100f, 50f, White, HudAnchor.TopLeft));

        RenderOverlay overlay = HudLayout.Resolve(hud, Width, Height * 2);

        OverlayRect rect = Assert.IsType<OverlayRect>(Assert.Single(overlay.Elements));
        Assert.Equal(20f, rect.X);
        Assert.Equal(40f, rect.Y);
        Assert.Equal(200f, rect.Width);
    }

    [Fact]
    public void TopRightMeasuresInwardFromTheRightEdge()
    {
        HudFrame hud = new();
        hud.AddRect(new HudRect(10f, 20f, 100f, 50f, White, HudAnchor.TopRight));

        RenderOverlay overlay = HudLayout.Resolve(hud, Width, Height);

        OverlayRect rect = Assert.IsType<OverlayRect>(Assert.Single(overlay.Elements));
        Assert.Equal(Width - 10f - 100f, rect.X, 3);
        Assert.Equal(20f, rect.Y);
    }

    [Fact]
    public void CenterCentresBothWays()
    {
        HudFrame hud = new();
        hud.AddRect(new HudRect(0f, 0f, 100f, 50f, White, HudAnchor.Center));

        RenderOverlay overlay = HudLayout.Resolve(hud, Width, Height);

        OverlayRect rect = Assert.IsType<OverlayRect>(Assert.Single(overlay.Elements));
        Assert.Equal((Width - 100f) / 2f, rect.X, 3);
        Assert.Equal((Height - 50f) / 2f, rect.Y, 3);
    }

    [Fact]
    public void BottomRowMeasuresUpFromTheBottomEdge()
    {
        HudFrame hud = new();
        hud.AddRect(new HudRect(0f, 10f, 100f, 50f, White, HudAnchor.BottomLeft));

        RenderOverlay overlay = HudLayout.Resolve(hud, Width, Height);

        OverlayRect rect = Assert.IsType<OverlayRect>(Assert.Single(overlay.Elements));
        Assert.Equal(Height - 10f - 50f, rect.Y, 3);
    }

    [Fact]
    public void MiddleRowCentresVertically()
    {
        HudFrame hud = new();
        hud.AddRect(new HudRect(0f, 0f, 100f, 50f, White, HudAnchor.Left));

        RenderOverlay overlay = HudLayout.Resolve(hud, Width, Height);

        OverlayRect rect = Assert.IsType<OverlayRect>(Assert.Single(overlay.Elements));
        Assert.Equal(0f, rect.X);
        Assert.Equal((Height - 50f) / 2f, rect.Y, 3);
    }

    [Fact]
    public void TextSizeScalesAndRoundsToIntegerPixels()
    {
        HudFrame hud = new();
        hud.AddText(new HudText("hi", 0f, 0f, 32f, White, HudAnchor.TopLeft));

        RenderOverlay overlay = HudLayout.Resolve(hud, Width, Height / 2);

        OverlayText text = Assert.IsType<OverlayText>(Assert.Single(overlay.Elements));
        Assert.Equal(16, text.PixelSize);
    }

    [Fact]
    public void CenteredTextIsOffsetByItsMeasuredWidth()
    {
        HudFrame hud = new();
        hud.AddText(new HudText("wider text here", 0f, 0f, 32f, White, HudAnchor.Center));

        RenderOverlay overlay = HudLayout.Resolve(hud, Width, Height);

        OverlayText text = Assert.IsType<OverlayText>(Assert.Single(overlay.Elements));
        float measuredWidth = TextLayout.Measure(text.Text, text.PixelSize).Width;
        Assert.Equal((Width - measuredWidth) / 2f, text.X, 1);
    }

    [Fact]
    public void EmissionOrderIsPreservedAcrossRectsAndTexts()
    {
        HudFrame hud = new();
        hud.AddText(new HudText("first", 0f, 0f, 32f, White, HudAnchor.TopLeft));
        hud.AddRect(new HudRect(0f, 0f, 10f, 10f, White, HudAnchor.TopLeft));
        hud.AddText(new HudText("last", 0f, 0f, 32f, White, HudAnchor.TopLeft));

        RenderOverlay overlay = HudLayout.Resolve(hud, Width, Height);

        Assert.IsType<OverlayText>(overlay.Elements[0]);
        Assert.IsType<OverlayRect>(overlay.Elements[1]);
        Assert.IsType<OverlayText>(overlay.Elements[2]);
    }
}
