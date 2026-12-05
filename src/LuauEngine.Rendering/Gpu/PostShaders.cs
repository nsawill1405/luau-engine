namespace LuauEngine.Rendering;

// fullscreen post pass sources. every fragment shader here is a single main with texture
// samples in binding order, because metal numbers texture slots by first appearance and
// program order inside one function is the order they appear in the spirv module
internal static class PostShaders
{
    public const string Vertex = @"#version 450

layout(location = 0) in vec2 vsNdcPosition;
layout(location = 0) out vec2 fsUv;

void main()
{
    // textures start at the top row, ndc y points up, so v mirrors the ndc y
    fsUv = vec2(vsNdcPosition.x * 0.5 + 0.5, 0.5 - vsNdcPosition.y * 0.5);
    gl_Position = vec4(vsNdcPosition, 0.5, 1.0);
}
";

    private const string UniformBlock = @"layout(set = 0, binding = 0) uniform PostUniforms
{
    vec4 Resolution;
    vec4 Params0;
    vec4 Params1;
    vec4 Params2;
};
";

    // brightpass: keeps only what passes the threshold, everything else black.
    // Params0.x is the threshold, Params0.y softens the knee around it
    public const string Brightpass = @"#version 450

" + UniformBlock + @"
layout(set = 1, binding = 0) uniform texture2D SourceTexture;
layout(set = 1, binding = 1) uniform sampler SourceSampler;

layout(location = 0) in vec2 fsUv;
layout(location = 0) out vec4 OutColor;

void main()
{
    vec3 color = texture(sampler2D(SourceTexture, SourceSampler), fsUv).rgb;
    float brightness = max(color.r, max(color.g, color.b));
    float knee = max(Params0.y, 0.0001);
    float soft = clamp(brightness - Params0.x + knee, 0.0, 2.0 * knee);
    soft = soft * soft / (4.0 * knee);
    float weight = max(soft, brightness - Params0.x) / max(brightness, 0.0001);
    OutColor = vec4(color * max(weight, 0.0), 1.0);
}
";

    // separable gaussian blur, one direction per pass. Params0.xy is the texel step
    public const string Blur = @"#version 450

" + UniformBlock + @"
layout(set = 1, binding = 0) uniform texture2D SourceTexture;
layout(set = 1, binding = 1) uniform sampler SourceSampler;

layout(location = 0) in vec2 fsUv;
layout(location = 0) out vec4 OutColor;

void main()
{
    vec2 step = Params0.xy;
    vec3 total = texture(sampler2D(SourceTexture, SourceSampler), fsUv).rgb * 0.227027;
    total += texture(sampler2D(SourceTexture, SourceSampler), fsUv + step * 1.3846).rgb * 0.316216;
    total += texture(sampler2D(SourceTexture, SourceSampler), fsUv - step * 1.3846).rgb * 0.316216;
    total += texture(sampler2D(SourceTexture, SourceSampler), fsUv + step * 3.2308).rgb * 0.070270;
    total += texture(sampler2D(SourceTexture, SourceSampler), fsUv - step * 3.2308).rgb * 0.070270;
    OutColor = vec4(total, 1.0);
}
";

    // composite: scene plus bloomed glow, then grading and the vignette in one pass.
    // Params0: bloomIntensity, vignetteStrength, brightness, contrast. Params1.x: saturation.
    // the scene sample comes before the bloom sample in the one function, which keeps
    // the metal texture slots in binding order
    public const string Composite = @"#version 450

" + UniformBlock + @"
layout(set = 1, binding = 0) uniform texture2D SceneTexture;
layout(set = 1, binding = 1) uniform sampler SceneSampler;
layout(set = 2, binding = 0) uniform texture2D BloomTexture;
layout(set = 2, binding = 1) uniform sampler BloomSampler;

layout(location = 0) in vec2 fsUv;
layout(location = 0) out vec4 OutColor;

void main()
{
    vec3 color = texture(sampler2D(SceneTexture, SceneSampler), fsUv).rgb;
    vec3 bloom = texture(sampler2D(BloomTexture, BloomSampler), fsUv).rgb;
    color += bloom * Params0.x;

    // grading around middle grey, then saturation toward the luma
    color = (color - vec3(0.5)) * Params0.w + vec3(0.5) + vec3(Params0.z);
    float luma = dot(color, vec3(0.299, 0.587, 0.114));
    color = mix(vec3(luma), color, Params1.x);

    // vignette darkens with distance from the center, shaped soft rather than circular-hard
    vec2 centered = fsUv - vec2(0.5);
    float edge = dot(centered, centered) * 2.0;
    color *= 1.0 - Params0.y * clamp(edge, 0.0, 1.0);

    OutColor = vec4(max(color, vec3(0.0)), 1.0);
}
";

    // wraps a .post author body with the fullscreen decls; the author's shader_main reads
    // the scene through scene_color(uv) or straight off SceneTexture
    public static string AssembleCustomEffect(string authorCode)
    {
        return @"#version 450

" + UniformBlock + @"
layout(set = 1, binding = 0) uniform texture2D SceneTexture;
layout(set = 1, binding = 1) uniform sampler SceneSampler;

layout(location = 0) in vec2 fsUv;
layout(location = 0) out vec4 OutColor;

void shader_main();

vec4 scene_color(vec2 uv);

void main()
{
    shader_main();
}

vec4 scene_color(vec2 uv)
{
    return texture(sampler2D(SceneTexture, SceneSampler), uv);
}

" + authorCode;
    }
}
