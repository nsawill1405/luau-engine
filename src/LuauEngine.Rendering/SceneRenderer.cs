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
    private readonly ShadowMap _shadowMap;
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
            _shadowMap = new ShadowMap(_device, _pipelines.ShadowLayout);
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

    // author-shader pipelines compile lazily on first use; a null entry means compilation
    // already failed once, so the object falls back to the engine lit pass from then on
    private readonly Dictionary<object, Pipeline?> _customPipelines = new();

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

    // fits an orthographic camera looking along the sun around everything the frame draws, so the
    // depth pass covers the whole scene; the extent never collapses for tiny or empty scenes
    private static RenderCamera? FitShadowCamera(
        IReadOnlyList<RenderItem> items,
        DirectionalLight? sun,
        out float shadowTexelSize)
    {
        shadowTexelSize = 0f;
        if (sun is null || items.Count == 0)
        {
            return null;
        }

        Vector3 center = Vector3.Zero;
        foreach (RenderItem item in items)
        {
            center += item.World.Translation;
        }

        center /= items.Count;
        float radius = 5f;
        foreach (RenderItem item in items)
        {
            float scaleBound = new Vector3(item.World.M11, item.World.M12, item.World.M13).Length();
            float distance = Vector3.Distance(item.World.Translation, center) + scaleBound;
            radius = Math.Max(radius, distance);
        }

        float extent = radius * 1.2f;
        shadowTexelSize = extent * 2f / ShadowMap.Size;
        Vector3 direction = Vector3.Normalize(sun.Direction);
        float distance_back = radius * 2f + 20f;
        Vector3 position = center - direction * distance_back;
        float yaw = MathF.Atan2(direction.X, direction.Z);
        float pitch = -MathF.Asin(Math.Clamp(direction.Y, -1f, 1f));
        Quaternion rotation = Quaternion.CreateFromYawPitchRoll(yaw, pitch, 0f);
        float farClip = distance_back + radius * 2.5f;
        return RenderCamera.Orthographic(position, rotation, extent * 2f, 1f, 0.1f, farClip);
    }

    private Pipeline PipelineFor(RenderItem item)
    {
        if (item.ShaderKey is null || item.Shader is null)
        {
            return _pipelines.Lit;
        }

        if (_customPipelines.TryGetValue(item.ShaderKey, out Pipeline? cached))
        {
            return cached ?? _pipelines.Lit;
        }

        Pipeline? pipeline = null;
        try
        {
            string vertexSource = ShaderAssembly.AssembleMeshVertex(item.Shader.VertexSource);
            string fragmentSource = ShaderAssembly.AssembleMeshFragment(item.Shader.FragmentSource);
            pipeline = _pipelines.CreateMeshPipeline(_device.ResourceFactory, vertexSource, fragmentSource);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // a broken author shader must not take the frame down; the object draws lit instead
            Console.WriteLine("shader compile failed: " + exception.Message.Split('\n')[0]);
        }

        _customPipelines[item.ShaderKey] = pipeline;
        return pipeline ?? _pipelines.Lit;
    }

    private PostChain? _postChain;

    public RenderedFrame Render(RenderFrameRequest request)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(request);

        RenderCamera? shadowCamera = FitShadowCamera(request.Items, request.Lights.Sun, out float shadowTexelSize);
        DrawUniforms frame = DrawUniformsBuilder.BuildFrame(
            request.Camera,
            request.Lights,
            _clipCorrection,
            shadowCamera,
            shadowTexelSize);
        List<RenderSprite> sortedSprites = SpriteOrder.BackToFront(request.Sprites, request.Camera.Position);
        List<DrawUniforms> draws = BuildDrawUniforms(frame, request.Items, sortedSprites);
        int gridDrawIndex = draws.Count - 1;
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

        int firstOverlaySlot = draws.Count - overlayPack.Spans.Count;
        int shadowSlotBase = draws.Count;
        if (shadowCamera is not null)
        {
            foreach (RenderItem item in request.Items)
            {
                DrawUniforms shadowSlot = frame;
                shadowSlot.View = shadowCamera.View;
                shadowSlot.Projection = shadowCamera.Projection * _clipCorrection;
                shadowSlot.World = item.World;
                draws.Add(shadowSlot);
            }
        }

        _drawUniforms.Write(draws);
        List<PreparedDraw> prepared = PrepareDraws(request.Items, sortedSprites);
        PrepareOverlayTextures(overlayPack);
        int itemCount = request.Items.Count;

        // the depth pass submits on its own: switching framebuffers mid-list interacts badly
        // with deferred clears on metal, and the extra submit costs next to nothing
        if (shadowCamera is not null)
        {
            _commands.Begin();
            _commands.SetFramebuffer(_shadowMap.Framebuffer);
            _commands.ClearDepthStencil(1f);
            RecordDraws(
                prepared,
                0,
                request.Items.Count,
                _pipelines.Shadow,
                null,
                uniformSlotBase: shadowSlotBase,
                bindTexture: false);
            _commands.End();
            _device.SubmitCommands(_commands);
        }

        _commands.Begin();
        _commands.SetFramebuffer(_targets.Framebuffer);
        RgbaFloat clearColor = new(request.ClearColor);
        _commands.ClearColorTarget(0, clearColor);
        _commands.ClearDepthStencil(1f);
        RecordSky(gridDrawIndex);
        // veldrid requires every layout in the pipeline bound even when the shader never samples it.
        // opaque items group by pipeline because the depth buffer, not draw order, decides visibility
        Dictionary<Pipeline, List<int>> itemsByPipeline = new();
        for (int itemIndex = 0; itemIndex < itemCount; itemIndex++)
        {
            Pipeline pipeline = PipelineFor(request.Items[itemIndex]);
            if (!itemsByPipeline.TryGetValue(pipeline, out List<int>? group))
            {
                group = new List<int>();
                itemsByPipeline[pipeline] = group;
            }

            group.Add(itemIndex);
        }

        foreach (KeyValuePair<Pipeline, List<int>> pair in itemsByPipeline)
        {
            RecordDrawsByIndex(prepared, pair.Value, pair.Key, _shadowMap.TextureSet);
        }
        if (request.DrawGrid)
        {
            RecordGrid(gridDrawIndex);
        }

        RecordDraws(prepared, itemCount, sortedSprites.Count, _pipelines.Sprite, null);
        RecordOverlay(overlayPack, firstOverlaySlot);

        // post passes composite into the chain's final texture when anything is enabled;
        // the readback follows whatever texture holds the finished frame
        Texture finalTexture = _targets.ColorTexture;
        if (request.Post is not null)
        {
            _postChain ??= new PostChain(_device);
            _postChain.EnsureSize(_targets.Width, _targets.Height, _targets.ColorTexture);
            if (_postChain.Record(_commands, _skyVertexBuffer, request.Post, _targets.ColorTexture))
            {
                finalTexture = _postChain.FinalTexture;
            }
        }

        // Veldrid queues clears until a render pass starts; switching framebuffers flushes them even when nothing drew
        _commands.SetFramebuffer(_flushFramebuffer);
        _targets.RecordCopyToStaging(_commands, finalTexture);
        _commands.End();
        _device.SubmitCommands(_commands);
        _device.WaitForIdle();

        byte[] pixels = _targets.ReadStagingPixels();
        return new RenderedFrame(_targets.Width, _targets.Height, pixels);
    }

    // drops cached gpu meshes, textures and shader pipelines so the next frame
    // re-uploads from the current asset data after a hot reload
    public void InvalidateAssetCaches()
    {
        _meshes.Clear();
        _textures.Clear();
        foreach (Pipeline? pipeline in _customPipelines.Values)
        {
            pipeline?.Dispose();
        }

        _customPipelines.Clear();
        _postChain?.InvalidatePipelines();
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
        _postChain?.Dispose();
        _targets.Dispose();
        _flushFramebuffer.Dispose();
        _flushTexture.Dispose();
        _gridVertexBuffer.Dispose();
        _skyVertexBuffer.Dispose();
        _shadowMap.Dispose();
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
