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

layout(location = 0) in vec3 Position;
layout(location = 1) in vec3 Normal;
layout(location = 2) in vec2 TexCoord;

layout(location = 0) out vec2 fsTexCoord;

void main()
{
    fsTexCoord = TextureRect.xy + (TexCoord * TextureRect.zw);
    gl_Position = Projection * View * World * vec4(Position, 1.0);
}
