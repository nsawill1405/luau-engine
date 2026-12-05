#version 450

layout(location = 0) out vec4 OutColor;

void main()
{
    OutColor = vec4(gl_FragCoord.z, 0.0, 0.0, 1.0);
}
