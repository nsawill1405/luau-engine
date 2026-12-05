using Veldrid;

namespace LuauEngine.Rendering;

internal sealed class PipelineSet : IDisposable
{
    public const PixelFormat ColorFormat = PixelFormat.R8_G8_B8_A8_UNorm;
    public const PixelFormat DepthFormat = PixelFormat.R32_Float;

    // mesh triangles follow the right-hand rule around their normal like OBJ files, which the
    // left-handed world mirrors into clockwise on screen, so clockwise faces are the front
    private static readonly RasterizerStateDescription CullBackClockwiseFront = new(
        FaceCullMode.Back,
        PolygonFillMode.Solid,
        FrontFace.Clockwise,
        depthClipEnabled: true,
        scissorTestEnabled: false);

    private readonly List<IDisposable> _ownedResources = new();

    public PipelineSet(ResourceFactory factory)
    {
        DrawLayout = factory.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription(
                "DrawUniforms",
                ResourceKind.UniformBuffer,
                ShaderStages.Vertex | ShaderStages.Fragment,
                ResourceLayoutElementOptions.DynamicBinding)));
        TextureLayout = factory.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription("BaseTexture", ResourceKind.TextureReadOnly, ShaderStages.Fragment),
            new ResourceLayoutElementDescription("BaseSampler", ResourceKind.Sampler, ShaderStages.Fragment)));
        ShadowLayout = factory.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription("ShadowTexture", ResourceKind.TextureReadOnly, ShaderStages.Fragment),
            new ResourceLayoutElementDescription("ShadowSampler", ResourceKind.Sampler, ShaderStages.Fragment)));
        _ownedResources.Add(DrawLayout);
        _ownedResources.Add(TextureLayout);
        _ownedResources.Add(ShadowLayout);

        OutputDescription output = new(
            new OutputAttachmentDescription(DepthFormat),
            new OutputAttachmentDescription(ColorFormat));
        ResourceLayout[] meshLayouts = { DrawLayout, TextureLayout };
        ResourceLayout[] litLayouts = { DrawLayout, TextureLayout, ShadowLayout };
        ResourceLayout[] gridLayouts = { DrawLayout };

        Lit = CreateMeshPipeline(
            factory,
            ShaderAssembly.AssembleMeshVertex(ShaderAssembly.DefaultVertexBody),
            ShaderAssembly.AssembleMeshFragment(ShaderAssembly.DefaultFragmentBody));
        Sprite = CreatePipeline(
            factory,
            "sprite",
            MeshVertexLayout(),
            meshLayouts,
            output,
            BlendStateDescription.SingleAlphaBlend,
            DepthStencilStateDescription.DepthOnlyLessEqualRead,
            RasterizerStateDescription.CullNone,
            PrimitiveTopology.TriangleList);
        Overlay = CreatePipeline(
            factory,
            "overlay",
            MeshVertexLayout(),
            meshLayouts,
            output,
            BlendStateDescription.SingleAlphaBlend,
            DepthStencilStateDescription.Disabled,
            RasterizerStateDescription.CullNone,
            PrimitiveTopology.TriangleList);
        OutputDescription shadowOutput = new(new OutputAttachmentDescription(DepthFormat));
        Shadow = CreatePipeline(
            factory,
            "shadow",
            MeshVertexLayout(),
            gridLayouts,
            shadowOutput,
            BlendStateDescription.SingleOverrideBlend,
            DepthStencilStateDescription.DepthOnlyLessEqual,
            CullBackClockwiseFront,
            PrimitiveTopology.TriangleList);
        Sky = CreatePipeline(
            factory,
            "sky",
            SkyVertexLayout(),
            gridLayouts,
            output,
            BlendStateDescription.SingleAlphaBlend,
            DepthStencilStateDescription.Disabled,
            RasterizerStateDescription.CullNone,
            PrimitiveTopology.TriangleList);
        Grid = CreatePipeline(
            factory,
            "grid",
            GridVertexLayout(),
            gridLayouts,
            output,
            BlendStateDescription.SingleAlphaBlend,
            DepthStencilStateDescription.DepthOnlyLessEqualRead,
            RasterizerStateDescription.CullNone,
            PrimitiveTopology.LineList);
    }

    public ResourceLayout DrawLayout { get; }

    public ResourceLayout TextureLayout { get; }

    public Pipeline Lit { get; }

    public Pipeline Sprite { get; }

    public Pipeline Overlay { get; }

    public ResourceLayout ShadowLayout { get; }

    public Pipeline Shadow { get; }

    public Pipeline Sky { get; }

    public Pipeline Grid { get; }

    public void Dispose()
    {
        for (int index = _ownedResources.Count - 1; index >= 0; index--)
        {
            _ownedResources[index].Dispose();
        }

        _ownedResources.Clear();
    }

    // lit-configuration pipeline from assembled sources; author shaders get one each,
    // compiled lazily and cached by the renderer
    public Pipeline CreateMeshPipeline(ResourceFactory factory, string vertexSource, string fragmentSource)
    {
        OutputDescription output = new(
            new OutputAttachmentDescription(DepthFormat),
            new OutputAttachmentDescription(ColorFormat));
        ResourceLayout[] litLayouts = { DrawLayout, TextureLayout, ShadowLayout };
        Shader[] shaders = ShaderLoader.Compile(factory, vertexSource, fragmentSource);
        foreach (Shader shader in shaders)
        {
            _ownedResources.Add(shader);
        }

        ShaderSetDescription shaderSet = new(new[] { MeshVertexLayout() }, shaders);
        GraphicsPipelineDescription description = new(
            BlendStateDescription.SingleOverrideBlend,
            DepthStencilStateDescription.DepthOnlyLessEqual,
            CullBackClockwiseFront,
            PrimitiveTopology.TriangleList,
            shaderSet,
            litLayouts,
            output);
        Pipeline pipeline = factory.CreateGraphicsPipeline(description);
        _ownedResources.Add(pipeline);
        return pipeline;
    }

    private Pipeline CreatePipeline(
        ResourceFactory factory,
        string shaderName,
        VertexLayoutDescription vertexLayout,
        ResourceLayout[] resourceLayouts,
        OutputDescription output,
        BlendStateDescription blend,
        DepthStencilStateDescription depth,
        RasterizerStateDescription rasterizer,
        PrimitiveTopology topology)
    {
        Shader[] shaders = ShaderLoader.Load(factory, shaderName);
        foreach (Shader shader in shaders)
        {
            _ownedResources.Add(shader);
        }

        ShaderSetDescription shaderSet = new(new[] { vertexLayout }, shaders);
        GraphicsPipelineDescription description = new(
            blend,
            depth,
            rasterizer,
            topology,
            shaderSet,
            resourceLayouts,
            output);
        Pipeline pipeline = factory.CreateGraphicsPipeline(description);
        _ownedResources.Add(pipeline);
        return pipeline;
    }

    private static VertexLayoutDescription MeshVertexLayout()
    {
        return new VertexLayoutDescription(
            Element("Position", VertexElementFormat.Float3),
            Element("Normal", VertexElementFormat.Float3),
            Element("TexCoord", VertexElementFormat.Float2));
    }

    private static VertexLayoutDescription SkyVertexLayout()
    {
        return new VertexLayoutDescription(
            Element("vsNdcPosition", VertexElementFormat.Float2));
    }

    private static VertexLayoutDescription GridVertexLayout()
    {
        return new VertexLayoutDescription(
            Element("Position", VertexElementFormat.Float3),
            Element("Color", VertexElementFormat.Float4));
    }

    // SPIR-V shaders bind vertex inputs by location, so every element uses the generic semantic
    private static VertexElementDescription Element(string name, VertexElementFormat format)
    {
        return new VertexElementDescription(name, VertexElementSemantic.TextureCoordinate, format);
    }
}
