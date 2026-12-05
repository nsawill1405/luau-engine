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

void main()
{
    // texture coordinates start at the bottom-left like OBJ files, texture rows start at the top
    vec2 textureCoordinate = vec2(fsTexCoord.x, 1.0 - fsTexCoord.y);
    vec4 surface = BaseColor * texture(sampler2D(BaseTexture, BaseSampler), textureCoordinate);
    vec3 normal = normalize(fsWorldNormal);
    vec3 light = AmbientColor.rgb;

    if (SunDirection.w > 0.5)
    {
        float sunAmount = max(dot(normal, -SunDirection.xyz), 0.0);
        light += SunColor.rgb * sunAmount;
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

    OutColor = vec4(min(surface.rgb * light, vec3(1.0)), surface.a);
}
