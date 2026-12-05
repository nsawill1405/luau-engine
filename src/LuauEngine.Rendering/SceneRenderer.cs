using System.Numerics;
using LuauEngine.Assets;
using Veldrid;

namespace LuauEngine.Rendering;

// draws a RenderFrameRequest into an offscreen color + depth target and reads the pixels back as RGBA
public sealed partial class SceneRenderer : IDisposable
{
    internal static readonly object WhiteTextureKey = new();
    private static readonly TextureData WhiteTexture = new(1, 1, new byte[] { 255, 255, 255, 255 });

    private readonly GraphicsDevice _device;
    private readonly CommandList _commands;
    private readonly PipelineSet _pipelines;
    private readonly DrawUniformBuffer _drawUniforms;
    private readonly GpuMeshCache _meshes;
    private readonly GpuTextureCache _textures;
    private readonly DeviceBuffer _gridVertexBuffer;
    private readonly uint _gridVertexCount;
    private readonly Texture _flushTexture;
    private readonly DeviceBuffer _skyVertexBuffer;
    private readonly Framebuffer _flushFramebuffer;
    private readonly Matrix4x4 _clipCorrection;
    private RenderTargets _targets;
    private DeviceBuffer? _overlayVertexBuffer;
    private int _overlayVertexCapacity;
    private bool _disposed;

    public SceneRenderer(int width, int height)
    {
        RequireSize(width, height);
        _device = CreateDevice();
        try
        {
            ResourceFactory factory = _device.ResourceFactory;
            _commands = factory.CreateCommandList();
            _pipelines = new PipelineSet(factory);
            _drawUniforms = new DrawUniformBuffer(_device, _pipelines.DrawLayout);
            _meshes = new GpuMeshCache(_device);
            _textures = new GpuTextureCache(_device, _pipelines.TextureLayout);

            float[] gridVertices = GridLines.Build();
            _gridVertexCount = (uint)(gridVertices.Length / GridLines.FloatsPerVertex);
            _gridVertexBuffer = factory.CreateBuffer(
                new BufferDescription((uint)(gridVertices.Length * sizeof(float)), BufferUsage.VertexBuffer));
            _device.UpdateBuffer(_gridVertexBuffer, 0, gridVertices);

            float[] skyTriangle = { -1f, -1f, 3f, -1f, -1f, 3f };
            _skyVertexBuffer = factory.CreateBuffer(
                new BufferDescription((uint)(skyTriangle.Length * sizeof(float)), BufferUsage.VertexBuffer));
            _device.UpdateBuffer(_skyVertexBuffer, 0, skyTriangle);

            _flushTexture = factory.CreateTexture(TextureDescription.Texture2D(
                1,
                1,
                mipLevels: 1,
                arrayLayers: 1,
                PipelineSet.ColorFormat,
                TextureUsage.RenderTarget));
            _flushFramebuffer = factory.CreateFramebuffer(new FramebufferDescription(null, _flushTexture));
            _clipCorrection = DrawUniformsBuilder.ClipCorrection(
                _device.IsClipSpaceYInverted,
                _device.IsDepthRangeZeroToOne);
            _targets = new RenderTargets(_device, width, height);
        }
        catch
        {
            _device.Dispose();
            throw;
        }
    }

    public int Width => _targets.Width;

    public int Height => _targets.Height;

    public string BackendName => _device.BackendType.ToString();

    public int CachedMeshCount => _meshes.Count;

    public int CachedTextureCount => _textures.Count;

    public void Resize(int width, int height)
    {
        ThrowIfDisposed();
        RequireSize(width, height);
        if (width == _targets.Width && height == _targets.Height)
        {
            return;
        }

        _device.WaitForIdle();
        _targets.Dispose();
        _targets = new RenderTargets(_device, width, height);
    }

    public RenderedFrame Render(RenderFrameRequest request)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(request);

        DrawUniforms frame = DrawUniformsBuilder.BuildFrame(request.Camera, request.Lights, _clipCorrection);
        List<RenderSprite> sortedSprites = SpriteOrder.BackToFront(request.Sprites, request.Camera.Position);
        List<DrawUniforms> draws = BuildDrawUniforms(frame, request.Items, sortedSprites);
        OverlayPackResult overlayPack = OverlayPacker.Pack(request.Overlay);
        Matrix4x4 pixelProjection = Matrix4x4.CreateOrthographicOffCenter(
            0f,
            _targets.Width,
            _targets.Height,
            0f,
            0.01f,
            10f) * _clipCorrection;
        foreach (OverlayDrawSpan span in overlayPack.Spans)
        {
            DrawUniforms slot = frame;
            slot.View = Matrix4x4.Identity;
            slot.Projection = pixelProjection;
            slot.World = Matrix4x4.Identity;
            slot.BaseColor = new Vector4(span.Color.R, span.Color.G, span.Color.B, span.Color.A);
            draws.Add(slot);
        }

        _drawUniforms.Write(draws);
        List<PreparedDraw> prepared = PrepareDraws(request.Items, sortedSprites);
        PrepareOverlayTextures(overlayPack);
        int itemCount = request.Items.Count;
        int firstOverlaySlot = draws.Count - overlayPack.Spans.Count;

        _commands.Begin();
        _commands.SetFramebuffer(_targets.Framebuffer);
        RgbaFloat clearColor = new(request.ClearColor);
        _commands.ClearColorTarget(0, clearColor);
        _commands.ClearDepthStencil(1f);
        RecordSky(gridDrawIndex: draws.Count - 1);
        RecordDraws(prepared, 0, itemCount, _pipelines.Lit);
        if (request.DrawGrid)
        {
            RecordGrid(gridDrawIndex: draws.Count - 1);
        }

        RecordDraws(prepared, itemCount, sortedSprites.Count, _pipelines.Sprite);
        RecordOverlay(overlayPack, firstOverlaySlot);

        // Veldrid queues clears until a render pass starts; switching framebuffers flushes them even when nothing drew
        _commands.SetFramebuffer(_flushFramebuffer);
        _targets.RecordCopyToStaging(_commands);
        _commands.End();
        _device.SubmitCommands(_commands);
        _device.WaitForIdle();

        byte[] pixels = _targets.ReadStagingPixels();
        return new RenderedFrame(_targets.Width, _targets.Height, pixels);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _device.WaitForIdle();
        _overlayVertexBuffer?.Dispose();
        _targets.Dispose();
        _flushFramebuffer.Dispose();
        _flushTexture.Dispose();
        _gridVertexBuffer.Dispose();
        _skyVertexBuffer.Dispose();
        _textures.Dispose();
        _meshes.Dispose();
        _drawUniforms.Dispose();
        _pipelines.Dispose();
        _commands.Dispose();
        _device.Dispose();
    }

    private static GraphicsDevice CreateDevice()
    {
        try
        {
            return OffscreenDeviceFactory.Create();
        }
        catch (VeldridException exception)
        {
            throw new RendererUnavailableException("No GPU device could be created: " + exception.Message, exception);
        }
        catch (DllNotFoundException exception)
        {
            string message = "The graphics driver library is missing: " + exception.Message;
            throw new RendererUnavailableException(message, exception);
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private static void RequireSize(int width, int height)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }
    }
}
