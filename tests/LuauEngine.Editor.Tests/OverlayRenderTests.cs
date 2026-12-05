using LuauEngine.Rendering;
using Xunit;

namespace LuauEngine.Editor.Tests;

// gpu coverage for the overlay pass: rects and baked-atlas text in framebuffer pixels
public sealed class OverlayRenderTests
{
    private const int Width = 320;
    private const int Height = 180;
    private const int BytesPerPixel = 4;

    [Fact]
    public void DrawsSolidRectAtExactPixels()
    {
        using SceneRenderer renderer = new(Width, Height);
        RenderOverlay overlay = new(new OverlayElement[]
        {
            new OverlayRect(10f, 20f, 30f, 40f, new Vector4Color(1f, 0f, 0f, 1f)),
        });
        RenderFrameRequest request = EmptyRequest() with { Overlay = overlay };

        RenderedFrame frame = renderer.Render(request);

        byte[] red = Pixel(frame, 20, 40);
        Assert.True(red[0] > 200 && red[1] < 60, "inside the rect is red: " + red[0] + "," + red[1]);
        byte[] outside = Pixel(frame, 5, 5);
        Assert.False(outside[0] > 200 && outside[1] < 60, "outside the rect is clear colour");
    }

    [Fact]
    public void DrawsTextGlyphsInsideTheTextBox()
    {
        using SceneRenderer renderer = new(Width, Height);
        RenderOverlay overlay = new(new OverlayElement[]
        {
            new OverlayText("HUD 123", 20f, 20f, 24, new Vector4Color(1f, 1f, 1f, 1f)),
        });
        RenderFrameRequest request = EmptyRequest() with { Overlay = overlay };

        RenderedFrame frame = renderer.Render(request);

        int litInsideBox = 0;
        for (int y = 20; y < 60; y++)
        {
            for (int x = 20; x < 180; x++)
            {
                byte[] pixel = Pixel(frame, x, y);
                if (pixel[0] > 100)
                {
                    litInsideBox++;
                }
            }
        }

        // several glyphs worth of coverage in a 24 px line
        Assert.True(litInsideBox > 150, "text coverage in box: " + litInsideBox);
    }

    [Fact]
    public void DrawsElementsInOrderSoLaterElementsWin()
    {
        using SceneRenderer renderer = new(Width, Height);
        RenderOverlay overlay = new(new OverlayElement[]
        {
            new OverlayRect(0f, 0f, 20f, 20f, new Vector4Color(1f, 0f, 0f, 1f)),
            new OverlayRect(0f, 0f, 20f, 20f, new Vector4Color(0f, 0f, 1f, 1f)),
        });
        RenderFrameRequest request = EmptyRequest() with { Overlay = overlay };

        RenderedFrame frame = renderer.Render(request);

        byte[] pixel = Pixel(frame, 10, 10);
        Assert.True(pixel[2] > 200 && pixel[0] < 60, "second rect paints over the first");
    }

    private static RenderFrameRequest EmptyRequest()
    {
        return new RenderFrameRequest(
            new RenderCamera(
                System.Numerics.Matrix4x4.Identity,
                System.Numerics.Matrix4x4.Identity,
                new System.Numerics.Vector3(0f, 0f, -10f)),
            new System.Numerics.Vector4(0.05f, 0.05f, 0.05f, 1f),
            Array.Empty<RenderItem>(),
            Array.Empty<RenderSprite>(),
            new RenderLights(new System.Numerics.Vector3(1f, 1f, 1f), null, Array.Empty<PointLight>()),
            false,
            Array.Empty<string>());
    }

    private static byte[] Pixel(RenderedFrame frame, int x, int y)
    {
        int offset = ((y * frame.Width) + x) * BytesPerPixel;
        byte[] pixel = new byte[4];
        Array.Copy(frame.RgbaPixels, offset, pixel, 0, 4);
        return pixel;
    }
}
