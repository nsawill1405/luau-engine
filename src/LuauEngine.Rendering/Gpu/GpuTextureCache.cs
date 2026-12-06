using LuauEngine.Assets;
using Veldrid;

namespace LuauEngine.Rendering;

internal sealed class GpuTextureCache : IDisposable
{
    private const PixelFormat TextureFormat = PixelFormat.R8_G8_B8_A8_UNorm;

    private readonly GraphicsDevice _device;
    private readonly ResourceLayout _textureLayout;
    private readonly Dictionary<object, GpuTexture> _textures = new();

    public GpuTextureCache(GraphicsDevice device, ResourceLayout textureLayout)
    {
        _device = device;
        _textureLayout = textureLayout;
    }

    public int Count => _textures.Count;

    public GpuTexture Get(object key, TextureData texture)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(texture);
        if (_textures.TryGetValue(key, out GpuTexture? cached))
        {
            if (ReferenceEquals(cached.Source, texture))
            {
                return cached;
            }

            cached.Dispose();
            _textures.Remove(key);
        }

        GpuTexture uploaded = Upload(texture);
        _textures.Add(key, uploaded);
        return uploaded;
    }

    public void Clear()
    {
        DisposeEntries();
    }

    public void Dispose()
    {
        DisposeEntries();
    }

    private void DisposeEntries()
    {
        foreach (GpuTexture texture in _textures.Values)
        {
            texture.Dispose();
        }

        _textures.Clear();
    }

    private GpuTexture Upload(TextureData data)
    {
        bool hasValidSize = data.Width > 0 && data.Height > 0;
        if (!hasValidSize || data.Rgba8.Length != data.Width * data.Height * 4)
        {
            throw new ArgumentException("Texture RGBA data does not match its size.", nameof(data));
        }

        ResourceFactory factory = _device.ResourceFactory;
        TextureDescription description = TextureDescription.Texture2D(
            (uint)data.Width,
            (uint)data.Height,
            mipLevels: 1,
            arrayLayers: 1,
            TextureFormat,
            TextureUsage.Sampled);
        Texture texture = factory.CreateTexture(description);
        _device.UpdateTexture(
            texture,
            data.Rgba8,
            x: 0,
            y: 0,
            z: 0,
            width: (uint)data.Width,
            height: (uint)data.Height,
            depth: 1,
            mipLevel: 0,
            arrayLayer: 0);
        TextureView view = factory.CreateTextureView(texture);
        ResourceSet textureSet = factory.CreateResourceSet(new ResourceSetDescription(
            _textureLayout,
            view,
            _device.LinearSampler));
        return new GpuTexture(data, texture, view, textureSet);
    }
}
