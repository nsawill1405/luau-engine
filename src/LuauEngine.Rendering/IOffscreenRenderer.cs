namespace LuauEngine.Rendering;

public interface IOffscreenRenderer : IDisposable
{
    int Width { get; }

    int Height { get; }

    string BackendName { get; }

    RenderedFrame Render(double intensity);
}
