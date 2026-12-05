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
};

layout(set = 1, binding = 0) uniform texture2D BaseTexture;
layout(set = 1, binding = 1) uniform sampler BaseSampler;

layout(location = 0) in vec3 fsWorldPosition;
layout(location = 1) in vec3 fsWorldNormal;
layout(location = 2) in vec2 fsTexCoord;

layout(location = 0) out vec4 OutColor;

// keeps the inverse-square term finite when a surface touches the light
const float MinimumDistanceSquared = 0.01;

// specular stays subtle and plastic like roblox materials: broad lobe, modest strength
const float SpecularShininess = 32.0;
const float SpecularStrength = 0.35;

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
        vec3 sunDiffuse = SunColor.rgb * max(dot(normal, -SunDirection.xyz), 0.0);
        vec3 halfway = normalize(viewDirection - SunDirection.xyz);
        float sunSpec = pow(max(dot(normal, halfway), 0.0), SpecularShininess) * SpecularStrength;
        // specular only appears where the diffuse term can see the sun at all
        specular += SunColor.rgb * sunSpec * step(0.001, dot(normal, -SunDirection.xyz));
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

    vec3 litSurface = surface.rgb * light + specular * surface.rgb;
    OutColor = vec4(min(litSurface, vec3(1.0)), surface.a);
}
