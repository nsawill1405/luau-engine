using System.Diagnostics;
using LuauEngine.Assets;
using LuauEngine.Rendering;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Services;

// owns the viewport's offscreen renderer and turns the current scene into one frame on request
public sealed class ViewportRenderSession : IDisposable
{
    private readonly SceneRenderer renderer;

    // particles animate off this clock in edit and play mode alike
    private readonly Stopwatch particleClock = Stopwatch.StartNew();

    public ViewportRenderSession(int width, int height)
    {
        renderer = new SceneRenderer(width, height);
    }

    public string BackendName => renderer.BackendName;

    public void InvalidateAssetCaches()
    {
        renderer.InvalidateAssetCaches();
    }

    // overrideCamera null draws through the scene's first camera
    public ViewportFrame Render(
        SceneDocument document,
        AssetDatabase? assets,
        RenderCamera? overrideCamera,
        int width,
        int height,
        bool drawGrid = true,
        bool drawScreenGui = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        Stopwatch stopwatch = Stopwatch.StartNew();
        renderer.Resize(width, height);
        RenderFrameRequest request = SceneRenderExtractor.Extract(
            document,
            assets,
            overrideCamera,
            width,
            height,
            drawGrid,
            drawScreenGui,
            particleClock.Elapsed.TotalSeconds);
        RenderedFrame frame = renderer.Render(request);
        stopwatch.Stop();
        return new ViewportFrame(frame, stopwatch.Elapsed.TotalMilliseconds, request.Warnings);
    }

    // draws a live world, used by play mode where the running world differs from the edited document
    public ViewportFrame Render(
        EcsWorld world,
        AssetDatabase? assets,
        RenderCamera? overrideCamera,
        int width,
        int height,
        bool drawGrid,
        LuauEngine.Gameplay.HudFrame? hud = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        Stopwatch stopwatch = Stopwatch.StartNew();
        renderer.Resize(width, height);
        RenderFrameRequest request = SceneRenderExtractor.Extract(
            world,
            assets,
            overrideCamera,
            width,
            height,
            drawGrid,
            elapsedSeconds: particleClock.Elapsed.TotalSeconds);
        if (hud is not null)
        {
            RenderOverlay scriptHud = LuauEngine.Gameplay.HudLayout.Resolve(hud, width, height);
            request = request with { Overlay = RenderOverlay.Combine(request.Overlay, scriptHud) };
        }

        RenderedFrame frame = renderer.Render(request);
        stopwatch.Stop();
        return new ViewportFrame(frame, stopwatch.Elapsed.TotalMilliseconds, request.Warnings);
    }

    public void Dispose()
    {
        renderer.Dispose();
    }
}
