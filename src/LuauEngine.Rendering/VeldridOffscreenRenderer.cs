using System.Reflection;
using System.Runtime.InteropServices;
using Veldrid;

namespace LuauEngine.Rendering;

public sealed class VeldridOffscreenRenderer : IOffscreenRenderer
{
    private static int _linuxCompatibilityRegistered;

    private readonly GraphicsDevice _device;
    private readonly ResourceFactory _factory;
    private readonly Texture _colorTarget;
    private readonly Texture _stagingTexture;
    private readonly Texture _flushTexture;
    private readonly Framebuffer _framebuffer;
    private readonly Framebuffer _flushFramebuffer;
    private readonly CommandList _commands;
    private bool _disposed;

    public VeldridOffscreenRenderer(int width, int height)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        Width = width;
        Height = height;
        RegisterLinuxVulkanCompatibility();

        var options = new GraphicsDeviceOptions(
            debug: false,
            swapchainDepthFormat: null,
            syncToVerticalBlank: false,
            resourceBindingModel: ResourceBindingModel.Improved,
            preferDepthRangeZeroToOne: true,
            preferStandardClipSpaceYDirection: true);

        _device = OperatingSystem.IsMacOS()
            ? GraphicsDevice.CreateMetal(options)
            : GraphicsDevice.CreateVulkan(options);
        _factory = _device.ResourceFactory;
        _colorTarget = CreateTexture(TextureUsage.RenderTarget);
        _stagingTexture = CreateTexture(TextureUsage.Staging);
        _flushTexture = _factory.CreateTexture(TextureDescription.Texture2D(
            1,
            1,
            mipLevels: 1,
            arrayLayers: 1,
            PixelFormat.R8_G8_B8_A8_UNorm,
            TextureUsage.RenderTarget));
        _framebuffer = _factory.CreateFramebuffer(new FramebufferDescription(null, _colorTarget));
        _flushFramebuffer = _factory.CreateFramebuffer(new FramebufferDescription(null, _flushTexture));
        _commands = _factory.CreateCommandList();
    }

    public int Width { get; }

    public int Height { get; }

    public string BackendName => _device.BackendType.ToString();

    public RenderedFrame Render(double intensity)
    {
        ThrowIfDisposed();

        var clampedIntensity = Math.Clamp(intensity, 0.0, 1.0);
        var red = 24 + (clampedIntensity * 8.0);
        var green = 28 + (clampedIntensity * 12.0);
        var blue = 34 + (clampedIntensity * 18.0);

        _commands.Begin();
        _commands.SetFramebuffer(_framebuffer);
        _commands.ClearColorTarget(0, new RgbaFloat((float)red / 255f, (float)green / 255f, (float)blue / 255f, 1f));
        // Veldrid queues the clear until a render pass starts; switching framebuffers flushes it.
        _commands.SetFramebuffer(_flushFramebuffer);
        _commands.CopyTexture(_colorTarget, _stagingTexture);
        _commands.End();
        _device.SubmitCommands(_commands);
        _device.WaitForIdle();

        var pixels = new byte[Width * Height * 4];
        var mapped = _device.Map(_stagingTexture, MapMode.Read);
        var sourceRowBytes = (int)mapped.RowPitch;
        var packedRowBytes = Width * 4;
        for (var row = 0; row < Height; row++)
        {
            var source = new IntPtr(mapped.Data.ToInt64() + (row * sourceRowBytes));
            Marshal.Copy(source, pixels, row * packedRowBytes, packedRowBytes);
        }

        _device.Unmap(_stagingTexture);
        return new RenderedFrame(Width, Height, pixels);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _commands.Dispose();
        _flushFramebuffer.Dispose();
        _framebuffer.Dispose();
        _flushTexture.Dispose();
        _stagingTexture.Dispose();
        _colorTarget.Dispose();
        _device.Dispose();
    }

    private Texture CreateTexture(TextureUsage usage)
    {
        return _factory.CreateTexture(TextureDescription.Texture2D(
            (uint)Width,
            (uint)Height,
            mipLevels: 1,
            arrayLayers: 1,
            PixelFormat.R8_G8_B8_A8_UNorm,
            usage));
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private static void RegisterLinuxVulkanCompatibility()
    {
        if (!OperatingSystem.IsLinux() || Interlocked.Exchange(ref _linuxCompatibilityRegistered, 1) != 0)
        {
            return;
        }

        var vulkanAssembly = Assembly.Load("vk");
        NativeLibrary.SetDllImportResolver(vulkanAssembly, (libraryName, assembly, searchPath) =>
        {
            if (libraryName != "libdl")
            {
                return IntPtr.Zero;
            }

            return NativeLibrary.Load("libdl.so.2");
        });
    }
}
