namespace LuauEngine.Rendering;

// assembles full glsl for mesh shaders: engine declarations, a wrapper main that keeps the
// metal texture binding order deterministic, then the author's shader_main and helpers.
// the engine's own lit pass is assembled from the same pieces, so custom shaders share
// exactly one lighting implementation with it
internal static class ShaderAssembly
{
    private const string UniformBlock = @"layout(set = 0, binding = 0) uniform DrawUniforms
{
    mat4 View;
    mat4 Projection;
    mat4 World;
    mat4 NormalMatrix;
    vec4 BaseColor;
    vec4 CameraPosition;
    vec4 AmbientColor;
    vec4 SunDirection;
    vec4 SunColor;
    vec4 PointPositions[4];
    vec4 PointColors[4];
    vec4 LightCounts;
    mat4 LightView;
    mat4 LightProjection;
    vec4 SpotPositions[4];
    vec4 SpotDirections[4];
    vec4 SpotColors[4];
    vec4 TextureRect;
};
";

    private const string VertexPreamble = @"#version 450

" + UniformBlock + @"
layout(location = 0) in vec3 Position;
layout(location = 1) in vec3 Normal;
layout(location = 2) in vec2 TexCoord;

layout(location = 0) out vec3 fsWorldPosition;
layout(location = 1) out vec3 fsWorldNormal;
layout(location = 2) out vec2 fsTexCoord;

void shader_main();

void main()
{
    shader_main();
}

";

    private const string FragmentPreamble = @"#version 450

" + UniformBlock + @"
layout(set = 1, binding = 0) uniform texture2D BaseTexture;
layout(set = 1, binding = 1) uniform sampler BaseSampler;
layout(set = 2, binding = 0) uniform texture2D ShadowTexture;
layout(set = 2, binding = 1) uniform sampler ShadowSampler;

layout(location = 0) in vec3 fsWorldPosition;
layout(location = 1) in vec3 fsWorldNormal;
layout(location = 2) in vec2 fsTexCoord;

layout(location = 0) out vec4 OutColor;

float luau_shadow(vec3 worldPosition, vec3 normal);
vec3 luau_lighting(vec3 worldPosition, vec3 normal);
vec3 luau_specular(vec3 worldPosition, vec3 normal);
void shader_main();

// metal numbers texture slots by first appearance in the spirv module and function bodies
// sit ahead of main there, so this wrapper samples both textures in binding order before
// anything else exists; without it whichever texture the author or helpers touch first
// would steal slot 0 and every sample would read the wrong image. the impossible compare
// keeps the samples live without changing the output
void main()
{
    vec4 orderBase = texture(sampler2D(BaseTexture, BaseSampler), vec2(0.0));
    vec4 orderShadow = texture(sampler2D(ShadowTexture, ShadowSampler), vec2(0.0));
    shader_main();
    if (orderBase.x + orderShadow.x < -1000.0)
    {
        OutColor = vec4(0.0);
    }
}

";

    private const string FragmentHelpers = @"
// keeps the inverse-square term finite when a surface touches the light
const float MinimumDistanceSquared = 0.01;

// specular stays subtle and plastic like roblox materials: broad lobe, modest strength
const float SpecularShininess = 32.0;
const float SpecularStrength = 0.35;

// the shadow map holds the sun's eye depth; pcf averages a 3x3 neighbourhood so edges
// come out soft instead of stair-stepped. 1 is fully lit, 0 fully shadowed
float luau_shadow(vec3 worldPosition, vec3 normal)
{
    vec4 lightClip = LightProjection * LightView * vec4(worldPosition, 1.0);
    if (lightClip.w <= 0.0)
    {
        return 1.0;
    }

    vec3 ndc = lightClip.xyz / lightClip.w;
    if (abs(ndc.x) > 1.0 || abs(ndc.y) > 1.0 || ndc.z < 0.0 || ndc.z > 1.0)
    {
        return 1.0;
    }

    vec2 uv = vec2(ndc.x * 0.5 + 0.5, 0.5 - ndc.y * 0.5);
    float facing = max(dot(normal, -SunDirection.xyz), 0.0);
    float bias = max(0.0015 * (1.0 - facing), 0.0004);
    float texel = 1.0 / 2048.0;
    float lit = 0.0;
    for (int x = -1; x <= 1; x++)
    {
        for (int y = -1; y <= 1; y++)
        {
            vec2 offset = vec2(float(x), float(y)) * texel;
            float stored = texture(sampler2D(ShadowTexture, ShadowSampler), uv + offset).r;
            lit += (ndc.z - bias <= stored) ? 1.0 : 0.0;
        }
    }

    return lit / 9.0;
}

// hemisphere ambient plus shadowed sun plus point lights: the multiplier a surface color
// wants to be scaled by for the engine's default lit look
vec3 luau_lighting(vec3 worldPosition, vec3 normal)
{
    float upAmount = normal.y * 0.5 + 0.5;
    vec3 skyAmbient = AmbientColor.rgb * vec3(1.05, 1.1, 1.25);
    vec3 groundAmbient = AmbientColor.rgb * vec3(0.55, 0.5, 0.42);
    vec3 light = mix(groundAmbient, skyAmbient, upAmount);

    if (SunDirection.w > 0.5)
    {
        float shadow = LightCounts.y > 0.5 ? luau_shadow(worldPosition, normal) : 1.0;
        light += SunColor.rgb * max(dot(normal, -SunDirection.xyz), 0.0) * shadow;
    }

    int pointCount = int(LightCounts.x);
    for (int index = 0; index < pointCount; index++)
    {
        vec3 toLight = PointPositions[index].xyz - worldPosition;
        float distanceSquared = max(dot(toLight, toLight), MinimumDistanceSquared);
        float radius = PointPositions[index].w;
        float falloff = min(PointColors[index].w / distanceSquared, 1.0);
        float window = clamp(1.0 - (distanceSquared / (radius * radius)), 0.0, 1.0);
        float facing = max(dot(normal, normalize(toLight)), 0.0);
        light += PointColors[index].rgb * (falloff * window * facing);
    }

    int spotCount = int(LightCounts.w);
    for (int index = 0; index < spotCount; index++)
    {
        vec3 toLight = SpotPositions[index].xyz - worldPosition;
        float distanceSquared = max(dot(toLight, toLight), MinimumDistanceSquared);
        float radius = SpotPositions[index].w;
        float falloff = min(1.0 / distanceSquared, 1.0);
        float window = clamp(1.0 - (distanceSquared / (radius * radius)), 0.0, 1.0);
        vec3 lightDirection = normalize(toLight);
        float innerCos = SpotDirections[index].w;
        float outerCos = SpotColors[index].w;
        float coneEdge = dot(-lightDirection, SpotDirections[index].xyz) - outerCos;
        float coneWidth = max(innerCos - outerCos, 0.0001);
        float cone = clamp(coneEdge / coneWidth, 0.0, 1.0);
        float facing = max(dot(normal, lightDirection), 0.0);
        light += SpotColors[index].rgb * (falloff * window * cone * cone * facing);
    }

    return light;
}

// the sun's specular lobe, shadowed the same way the diffuse term is
vec3 luau_specular(vec3 worldPosition, vec3 normal)
{
    if (SunDirection.w <= 0.5)
    {
        return vec3(0.0);
    }

    vec3 viewDirection = normalize(CameraPosition.xyz - worldPosition);
    vec3 halfway = normalize(viewDirection - SunDirection.xyz);
    float lobe = pow(max(dot(normal, halfway), 0.0), SpecularShininess) * SpecularStrength;
    float shadow = LightCounts.y > 0.5 ? luau_shadow(worldPosition, normal) : 1.0;
    return SunColor.rgb * lobe * step(0.001, dot(normal, -SunDirection.xyz)) * shadow;
}
";

    // the engine lit pass in shader_main form, so built-in and author shaders share one path
    public const string DefaultVertexBody = @"void shader_main()
{
    vec4 worldPosition = World * vec4(Position, 1.0);
    fsWorldPosition = worldPosition.xyz;
    fsWorldNormal = (NormalMatrix * vec4(Normal, 0.0)).xyz;
    fsTexCoord = TexCoord;
    gl_Position = Projection * View * worldPosition;
}
";

    public const string DefaultFragmentBody = @"void shader_main()
{
    // texture coordinates start at the bottom-left like OBJ files, texture rows start at the top
    vec2 textureCoordinate = vec2(fsTexCoord.x, 1.0 - fsTexCoord.y);
    vec4 surface = BaseColor * texture(sampler2D(BaseTexture, BaseSampler), textureCoordinate);
    vec3 normal = normalize(fsWorldNormal);
    vec3 light = luau_lighting(fsWorldPosition, normal);
    vec3 specular = luau_specular(fsWorldPosition, normal);
    vec3 litSurface = surface.rgb * light + specular * surface.rgb;
    OutColor = vec4(min(litSurface, vec3(1.0)), surface.a);
}
";

    public static string AssembleMeshVertex(string authorCode)
    {
        return VertexPreamble + authorCode;
    }

    public static string AssembleMeshFragment(string authorCode)
    {
        return FragmentPreamble + authorCode + FragmentHelpers;
    }
}
