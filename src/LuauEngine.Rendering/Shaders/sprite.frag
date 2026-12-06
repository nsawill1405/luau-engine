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

layout(location = 0) in vec2 fsTexCoord;

layout(location = 0) out vec4 OutColor;

void main()
{
    // texture coordinates start at the bottom-left, texture rows start at the top
    vec2 textureCoordinate = vec2(fsTexCoord.x, 1.0 - fsTexCoord.y);
    OutColor = BaseColor * texture(sampler2D(BaseTexture, BaseSampler), textureCoordinate);
}
