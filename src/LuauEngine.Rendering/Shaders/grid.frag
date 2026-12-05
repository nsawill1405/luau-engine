#version 450

layout(location = 0) in vec4 fsColor;

layout(location = 0) out vec4 OutColor;

void main()
{
    OutColor = fsColor;
}
