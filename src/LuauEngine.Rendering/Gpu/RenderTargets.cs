using System.Runtime.InteropServices;
using Veldrid;

namespace LuauEngine.Rendering;

// color + depth framebuffer of one size plus the staging texture used to read pixels back
internal sealed class RenderTargets : IDisposable
{
    private const int BytesPerPixel = 4;

    private readonly GraphicsDevice _device;
    private readonly Texture _colorTexture;
    private readonly Texture _depthTexture;
    private readonly Texture _stagingTexture;

    public RenderTargets(GraphicsDevice device, int width, int height)
    {
        _device = device;
        Width = width;
        Height = height;

        ResourceFactory factory = device.ResourceFactory;
        TextureUsage colorUsage = TextureUsage.RenderTarget | TextureUsage.Sampled;
        _colorTexture = factory.CreateTexture(Describe(PipelineSet.ColorFormat, colorUsage));
        _depthTexture = factory.CreateTexture(Describe(PipelineSet.DepthFormat, TextureUsage.DepthStencil));
        _stagingTexture = factory.CreateTexture(Describe(PipelineSet.ColorFormat, TextureUsage.Staging));
        Framebuffer = factory.CreateFramebuffer(new FramebufferDescription(_depthTexture, _colorTexture));
    }

    public int Width { get; }

    public int Height { get; }

    public Framebuffer Framebuffer { get; }

    public Texture ColorTexture => _colorTexture;

    public void RecordCopyToStaging(CommandList commands, Texture? source = null)
    {
        commands.CopyTexture(source ?? _colorTexture, _stagingTexture);
    }

    public byte[] ReadStagingPixels()
    {
        int packedRowBytes = Width * BytesPerPixel;
        byte[] pixels = new byte[packedRowBytes * Height];
        MappedResource mapped = _device.Map(_stagingTexture, MapMode.Read);
        try
        {
            long rowPitch = mapped.RowPitch;
            long baseAddress = mapped.Data.ToInt64();
            for (int row = 0; row < Height; row++)
            {
                IntPtr source = new(baseAddress + (row * rowPitch));
                Marshal.Copy(source, pixels, row * packedRowBytes, packedRowBytes);
            }
        }
        finally
        {
            _device.Unmap(_stagingTexture);
        }

        return pixels;
    }

    public void Dispose()
    {
        Framebuffer.Dispose();
        _stagingTexture.Dispose();
        _depthTexture.Dispose();
        _colorTexture.Dispose();
    }

    private TextureDescription Describe(PixelFormat format, TextureUsage usage)
    {
        return TextureDescription.Texture2D(
            (uint)Width,
            (uint)Height,
            mipLevels: 1,
            arrayLayers: 1,
            format,
            usage);
    }
}
