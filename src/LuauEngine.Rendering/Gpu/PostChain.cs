using System.Numerics;
using LuauEngine.Assets;
using Veldrid;

namespace LuauEngine.Rendering;

// fullscreen post chain: ping-pong textures, per-effect pipelines and the uniform pool.
// passes run scene to custom effect to bloom (brightpass, blur h, blur v) to composite,
// and the composite holds the graded final image
internal sealed class PostChain : IDisposable
{
    private const int UniformSlots = 8;
    private const uint UniformBytes = 64;

    private readonly GraphicsDevice _device;
    private readonly List<IDisposable> _owned = new();
    private readonly DeviceBuffer[] _uniformBuffers;
    private readonly ResourceLayout _uniformLayout;
    private readonly ResourceLayout _sourceLayout;
    private readonly ResourceLayout _compositeSourceLayout;
    private readonly Sampler _sampler;
    private readonly Pipeline _brightpassPipeline;
    private readonly Pipeline _blurPipeline;
    private readonly Pipeline _compositePipeline;
    private readonly Dictionary<object, Pipeline?> _customPipelines = new();
    private readonly List<IDisposable> _sizedOwned = new();
    private readonly ResourceSet[] _uniformSets;
    private Texture? _textureA;
    private Texture? _textureB;
    private Texture? _textureC;
    private Framebuffer? _framebufferA;
    private Framebuffer? _framebufferB;
    private Framebuffer? _framebufferC;
    private ResourceSet? _sourceSetA;
    private ResourceSet? _sourceSetB;
    private ResourceSet? _sourceSetC;
    private ResourceSet? _compositeBloomSetB;
    private ResourceSet? _mainSourceSet;
    private int _width;
    private int _height;

    public PostChain(GraphicsDevice device)
    {
        _device = device;
        ResourceFactory factory = device.ResourceFactory;
        _uniformLayout = factory.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription("PostUniforms", ResourceKind.UniformBuffer, ShaderStages.Fragment)));
        _sourceLayout = factory.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription("SourceTexture", ResourceKind.TextureReadOnly, ShaderStages.Fragment),
            new ResourceLayoutElementDescription("SourceSampler", ResourceKind.Sampler, ShaderStages.Fragment)));
        _compositeSourceLayout = factory.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription("BloomTexture", ResourceKind.TextureReadOnly, ShaderStages.Fragment),
            new ResourceLayoutElementDescription("BloomSampler", ResourceKind.Sampler, ShaderStages.Fragment)));
        _sampler = factory.CreateSampler(new SamplerDescription(
            SamplerAddressMode.Clamp,
            SamplerAddressMode.Clamp,
            SamplerAddressMode.Clamp,
            SamplerFilter.MinLinear_MagLinear_MipPoint,
            null,
            0,
            0,
            1,
            0,
            SamplerBorderColor.OpaqueBlack));
        _owned.Add(_uniformLayout);
        _owned.Add(_sourceLayout);
        _owned.Add(_compositeSourceLayout);
        _owned.Add(_sampler);

        _uniformBuffers = new DeviceBuffer[UniformSlots];
        _uniformSets = new ResourceSet[UniformSlots];
        for (int index = 0; index < UniformSlots; index++)
        {
            var description = new BufferDescription(UniformBytes, BufferUsage.UniformBuffer);
            _uniformBuffers[index] = factory.CreateBuffer(description);
            _uniformSets[index] = factory.CreateResourceSet(
                new ResourceSetDescription(_uniformLayout, _uniformBuffers[index]));
            _owned.Add(_uniformBuffers[index]);
            _owned.Add(_uniformSets[index]);
        }

        OutputDescription output = new(null, new OutputAttachmentDescription(PipelineSet.ColorFormat));
        ResourceLayout[] singleSource = { _uniformLayout, _sourceLayout };
        ResourceLayout[] compositeSource = { _uniformLayout, _sourceLayout, _compositeSourceLayout };
        _brightpassPipeline = CreatePipeline(factory, PostShaders.Brightpass, singleSource, output);
        _blurPipeline = CreatePipeline(factory, PostShaders.Blur, singleSource, output);
        _compositePipeline = CreatePipeline(factory, PostShaders.Composite, compositeSource, output);
    }

    private Pipeline CreatePipeline(
        ResourceFactory factory,
        string fragmentSource,
        ResourceLayout[] layouts,
        OutputDescription output)
    {
        Shader[] shaders = ShaderLoader.Compile(factory, PostShaders.Vertex, fragmentSource);
        foreach (Shader shader in shaders)
        {
            _owned.Add(shader);
        }

        VertexLayoutDescription vertexLayout = new(
            new VertexElementDescription(
                "vsNdcPosition", VertexElementSemantic.TextureCoordinate, VertexElementFormat.Float2));
        ShaderSetDescription shaderSet = new(new[] { vertexLayout }, shaders);
        GraphicsPipelineDescription description = new(
            BlendStateDescription.SingleOverrideBlend,
            DepthStencilStateDescription.Disabled,
            RasterizerStateDescription.CullNone,
            PrimitiveTopology.TriangleList,
            shaderSet,
            layouts,
            output);
        Pipeline pipeline = factory.CreateGraphicsPipeline(description);
        _owned.Add(pipeline);
        return pipeline;
    }

    // post textures ride at frame size and follow resizes; the main color texture is
    // recreated by the render targets on resize too, so the key includes the instance
    public void EnsureSize(int width, int height, Texture mainColorTexture)
    {
        bool sizeMatches = _width == width && _height == height && _textureA is not null;
        if (sizeMatches && ReferenceEquals(mainColorTexture, _boundMainTexture))
        {
            return;
        }

        DisposeTargets();
        _width = width;
        _height = height;
        ResourceFactory factory = _device.ResourceFactory;
        (_textureA, _framebufferA, _sourceSetA) = CreateTarget(factory, width, height);
        (_textureB, _framebufferB, _sourceSetB) = CreateTarget(factory, width, height);
        (_textureC, _framebufferC, _sourceSetC) = CreateTarget(factory, width, height);
        _mainSourceSet = factory.CreateResourceSet(
            new ResourceSetDescription(_sourceLayout, mainColorTexture, _sampler));
        _compositeBloomSetB = factory.CreateResourceSet(
            new ResourceSetDescription(_compositeSourceLayout, _textureB, _sampler));
        _sizedOwned.Add(_mainSourceSet);
        _sizedOwned.Add(_compositeBloomSetB);
        _boundMainTexture = mainColorTexture;
    }

    private Texture? _boundMainTexture;

    private (Texture texture, Framebuffer framebuffer, ResourceSet sourceSet) CreateTarget(
        ResourceFactory factory,
        int width,
        int height)
    {
        Texture texture = factory.CreateTexture(TextureDescription.Texture2D(
            (uint)width,
            (uint)height,
            mipLevels: 1,
            arrayLayers: 1,
            PipelineSet.ColorFormat,
            TextureUsage.RenderTarget | TextureUsage.Sampled));
        Framebuffer framebuffer = factory.CreateFramebuffer(
            new FramebufferDescription(null, texture));
        ResourceSet sourceSet = factory.CreateResourceSet(
            new ResourceSetDescription(_sourceLayout, texture, _sampler));
        _sizedOwned.Add(texture);
        _sizedOwned.Add(framebuffer);
        _sizedOwned.Add(sourceSet);
        return (texture, framebuffer, sourceSet);
    }

    private Pipeline? CustomPipeline(object key, PostEffectData effect)
    {
        if (_customPipelines.TryGetValue(key, out Pipeline? cached))
        {
            return cached;
        }

        Pipeline? pipeline = null;
        try
        {
            OutputDescription output = new(null, new OutputAttachmentDescription(PipelineSet.ColorFormat));
            ResourceLayout[] layouts = { _uniformLayout, _sourceLayout };
            string fragmentSource = PostShaders.AssembleCustomEffect(effect.FragmentSource);
            pipeline = CreatePipeline(_device.ResourceFactory, fragmentSource, layouts, output);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Console.WriteLine("post effect compile failed: " + exception.Message.Split('\n')[0]);
        }

        _customPipelines[key] = pipeline;
        return pipeline;
    }

    // records the whole chain and leaves the final image in texture C; returns false when
    // nothing is enabled and the scene color texture should copy straight through
    public bool Record(CommandList commands, DeviceBuffer fullscreenTriangle, RenderPost post, Texture sceneTexture)
    {
        if (!post.AnythingEnabled || _textureA is null || _mainSourceSet is null)
        {
            return false;
        }

        ResourceSet sceneSource = _mainSourceSet;
        Texture currentTexture = sceneTexture;

        // custom effect first, so bloom and grading work on whatever it produces
        if (post.HasEffect && post.EffectKey is not null && post.Effect is not null)
        {
            Pipeline? customPipeline = CustomPipeline(post.EffectKey, post.Effect);
            if (customPipeline is not null)
            {
                WriteUniforms(0, Vector4.Zero, Vector4.Zero, Vector4.Zero);
                RecordPass(commands, customPipeline, 0, sceneSource, null, _framebufferA!, fullscreenTriangle);
                currentTexture = _textureA!;
                sceneSource = _sourceSetA!;
            }
        }

        Texture bloomTexture = _textureB!;
        if (post.HasBloom)
        {
            WriteUniforms(1, new Vector4(post.BloomThreshold, 0.3f, 0f, 0f), Vector4.Zero, Vector4.Zero);
            RecordPass(commands, _brightpassPipeline, 1, sceneSource, null, _framebufferB!, fullscreenTriangle);
            float texelX = 1f / _width;
            float texelY = 1f / _height;
            WriteUniforms(2, new Vector4(texelX, 0f, 0f, 0f), Vector4.Zero, Vector4.Zero);
            RecordPass(commands, _blurPipeline, 2, _sourceSetB!, null, _framebufferC!, fullscreenTriangle);
            WriteUniforms(3, new Vector4(0f, texelY, 0f, 0f), Vector4.Zero, Vector4.Zero);
            RecordPass(commands, _blurPipeline, 3, _sourceSetC!, null, _framebufferB!, fullscreenTriangle);
        }

        Vector4 compositeParams0 = new(post.BloomIntensity, post.VignetteStrength, post.Brightness, post.Contrast);
        Vector4 compositeParams1 = new(post.Saturation, 0f, 0f, 0f);
        WriteUniforms(4, compositeParams0, compositeParams1, Vector4.Zero);
        RecordPass(
            commands,
            _compositePipeline,
            4,
            sceneSource,
            _compositeBloomSetB,
            _framebufferC!,
            fullscreenTriangle);
        return true;
    }

    public Texture FinalTexture => _textureC!;

    private void WriteUniforms(int slot, Vector4 params0, Vector4 params1, Vector4 params2)
    {
        Vector4 resolution = new(_width, _height, 1f / Math.Max(_width, 1), 1f / Math.Max(_height, 1));
        Vector4[] values = { resolution, params0, params1, params2 };
        _device.UpdateBuffer(_uniformBuffers[slot], 0, values);
    }

    private void RecordPass(
        CommandList commands,
        Pipeline pipeline,
        int uniformSlot,
        ResourceSet sourceSet,
        ResourceSet? compositeBloomSet,
        Framebuffer target,
        DeviceBuffer fullscreenTriangle)
    {
        commands.SetFramebuffer(target);
        commands.SetPipeline(pipeline);
        commands.SetGraphicsResourceSet(0, _uniformSets[uniformSlot]);
        commands.SetGraphicsResourceSet(1, sourceSet);
        if (compositeBloomSet is not null)
        {
            commands.SetGraphicsResourceSet(2, compositeBloomSet);
        }

        commands.SetVertexBuffer(0, fullscreenTriangle);
        commands.Draw(3);
    }

    // drops cached per-effect pipelines so edited .post shaders recompile on the next frame
    public void InvalidatePipelines()
    {
        foreach (Pipeline? pipeline in _customPipelines.Values)
        {
            pipeline?.Dispose();
        }

        _customPipelines.Clear();
    }

    private void DisposeTargets()
    {
        foreach (IDisposable disposable in _sizedOwned)
        {
            disposable.Dispose();
        }

        _sizedOwned.Clear();
        _textureA = null;
        _boundMainTexture = null;
    }

    public void Dispose()
    {
        DisposeTargets();
        for (int index = _owned.Count - 1; index >= 0; index--)
        {
            _owned[index].Dispose();
        }

        _owned.Clear();
    }
}
