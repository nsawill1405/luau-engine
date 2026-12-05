using LuauEngine.Rendering;

namespace LuauEngine.Editor.Services;

public sealed record ViewportFrame(RenderedFrame Frame, double RenderMilliseconds, IReadOnlyList<string> Warnings);
