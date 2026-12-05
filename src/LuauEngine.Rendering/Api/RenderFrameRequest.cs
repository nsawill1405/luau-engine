using System.Numerics;

namespace LuauEngine.Rendering;

public sealed record RenderFrameRequest(
    RenderCamera Camera,
    Vector4 ClearColor,
    IReadOnlyList<RenderItem> Items,
    IReadOnlyList<RenderSprite> Sprites,
    RenderLights Lights,
    bool DrawGrid,
    IReadOnlyList<string> Warnings)
{
    // drawn after everything else, in framebuffer pixels; empty for most callers
    public RenderOverlay Overlay { get; init; } = RenderOverlay.Empty;

    // post effects for the frame, extracted from the camera's post processing component
    public RenderPost? Post { get; init; }
}
