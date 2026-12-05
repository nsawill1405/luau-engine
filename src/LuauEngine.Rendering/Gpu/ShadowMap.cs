using Veldrid;

namespace LuauEngine.Rendering;

// the depth-only texture the sun renders into and the resource set lit draws sample it through
internal sealed class ShadowMap : IDisposable
{
    public const int Size = 2048;

    public ShadowMap(GraphicsDevice device, ResourceLayout layout)
    {
        ResourceFactory factory = device.ResourceFactory;
        Texture = factory.CreateTexture(TextureDescription.Texture2D(
            Size,
            Size,
            mipLevels: 1,
            arrayLayers: 1,
            PipelineSet.DepthFormat,
            TextureUsage.DepthStencil | TextureUsage.Sampled));
        ColorTexture = factory.CreateTexture(TextureDescription.Texture2D(
            Size,
            Size,
            mipLevels: 1,
            arrayLayers: 1,
            PipelineSet.ColorFormat,
            TextureUsage.RenderTarget | TextureUsage.Sampled));
        Framebuffer = factory.CreateFramebuffer(new FramebufferDescription(Texture, ColorTexture));
        // depth textures reject anisotropic filtering on metal; plain bilinear is what pcf expects
        Sampler sampler = factory.CreateSampler(new SamplerDescription(SamplerAddressMode.Clamp, SamplerAddressMode.Clamp, SamplerAddressMode.Clamp, SamplerFilter.MinLinear_MagLinear_MipPoint, null, 0, 0, 1, 0, SamplerBorderColor.OpaqueBlack));
        TextureSet = factory.CreateResourceSet(new ResourceSetDescription(layout, ColorTexture, sampler));
        SamplerOwned = sampler;
    }

    public Texture Texture { get; }

    // unused output; exists because metal misbehaves on framebuffers with no color attachment
    public Texture ColorTexture { get; }

    public Framebuffer Framebuffer { get; }

    public ResourceSet TextureSet { get; }

    private Sampler SamplerOwned { get; }

    public void Dispose()
    {
        TextureSet.Dispose();
        SamplerOwned.Dispose();
        Framebuffer.Dispose();
        ColorTexture.Dispose();
        Texture.Dispose();
    }
}
