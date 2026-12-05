using LuauEngine.Assets;
using Veldrid;

namespace LuauEngine.Rendering;

internal sealed class GpuTexture : IDisposable
{
    public GpuTexture(TextureData source, Texture texture, TextureView view, ResourceSet textureSet)
    {
        Source = source;
        Texture = texture;
        View = view;
        TextureSet = textureSet;
    }

    public TextureData Source { get; }

    public Texture Texture { get; }

    public TextureView View { get; }

    // this texture and the shared sampler, bound as set 1
    public ResourceSet TextureSet { get; }

    public void Dispose()
    {
        TextureSet.Dispose();
        View.Dispose();
        Texture.Dispose();
    }
}
