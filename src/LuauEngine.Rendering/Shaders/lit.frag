#version 450

// one block per draw holding frame and object data. Veldrid.SPIRV numbers Metal buffers by first use,
// not by set, so every stage reads exactly one uniform buffer to keep the binding order unambiguous.
layout(set = 0, binding = 0) uniform DrawUniforms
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

layout(set = 1, binding = 0) uniform texture2D BaseTexture;
layout(set = 1, binding = 1) uniform sampler BaseSampler;
layout(set = 2, binding = 0) uniform texture2D ShadowTexture;
layout(set = 2, binding = 1) uniform sampler ShadowSampler;

layout(location = 0) in vec3 fsWorldPosition;
layout(location = 1) in vec3 fsWorldNormal;
layout(location = 2) in vec2 fsTexCoord;

layout(location = 0) out vec4 OutColor;

// keeps the inverse-square term finite when a surface touches the light
const float MinimumDistanceSquared = 0.01;

// specular stays subtle and plastic like roblox materials: broad lobe, modest strength
const float SpecularShininess = 32.0;
const float SpecularStrength = 0.35;

// metal numbers textures by where they first appear in the spirv module, and function
// bodies sit ahead of main there, so ShadowAmount is defined after main on purpose:
// the base texture stays texture(0), matching the order veldrid binds the sets in
float ShadowAmount(vec3 worldPosition, vec3 normal, vec3 sunDirection);

void main()
{
    // texture coordinates start at the bottom-left like OBJ files, texture rows start at the top
    vec2 textureCoordinate = vec2(fsTexCoord.x, 1.0 - fsTexCoord.y);
    vec4 surface = BaseColor * texture(sampler2D(BaseTexture, BaseSampler), textureCoordinate);
    vec3 normal = normalize(fsWorldNormal);
    vec3 viewDirection = normalize(CameraPosition.xyz - fsWorldPosition);

    // hemisphere ambient: the sky lights upward faces cool and bright, the ground bounces
    // warm and dim, so even unlit faces pick up shape instead of one flat wash
    float upAmount = normal.y * 0.5 + 0.5;
    vec3 skyAmbient = AmbientColor.rgb * vec3(1.05, 1.1, 1.25);
    vec3 groundAmbient = AmbientColor.rgb * vec3(0.55, 0.5, 0.42);
    vec3 light = mix(groundAmbient, skyAmbient, upAmount);
    vec3 specular = vec3(0.0);

    if (SunDirection.w > 0.5)
    {
        float shadow = LightCounts.y > 0.5 ? ShadowAmount(fsWorldPosition, normal, SunDirection.xyz) : 1.0;
        vec3 sunDiffuse = SunColor.rgb * max(dot(normal, -SunDirection.xyz), 0.0) * shadow;
        vec3 halfway = normalize(viewDirection - SunDirection.xyz);
        float sunSpec = pow(max(dot(normal, halfway), 0.0), SpecularShininess) * SpecularStrength;
        // specular only appears where the diffuse term can see the sun at all
        specular += SunColor.rgb * sunSpec * step(0.001, dot(normal, -SunDirection.xyz)) * shadow;
        light += sunDiffuse;
    }

    int pointCount = int(LightCounts.x);
    for (int index = 0; index < pointCount; index++)
    {
        vec3 toLight = PointPositions[index].xyz - fsWorldPosition;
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
        vec3 toLight = SpotPositions[index].xyz - fsWorldPosition;
        float distanceSquared = max(dot(toLight, toLight), MinimumDistanceSquared);
        float radius = SpotPositions[index].w;
        // intensity is folded into the color, so the inverse-square term saturates within a meter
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

    vec3 litSurface = surface.rgb * light + specular * surface.rgb;
    OutColor = vec4(min(litSurface, vec3(1.0)), surface.a);
}

// the shadow map holds fragment depth in its red channel, written by the sun's depth pass;
// pcf averages a 3x3 neighbourhood so edges come out soft instead of stair-stepped
float ShadowAmount(vec3 worldPosition, vec3 normal, vec3 sunDirection)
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
    float facing = max(dot(normal, -sunDirection), 0.0);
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
