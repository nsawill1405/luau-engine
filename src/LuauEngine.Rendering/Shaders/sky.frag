#version 450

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

layout(location = 0) in vec2 fsNdc;
layout(location = 0) out vec4 OutColor;

void main()
{
    // unproject the pixel back to a world ray: the sky sits at infinity so only the direction matters
    mat4 inverseViewProjection = inverse(Projection * View);
    vec4 farPoint = inverseViewProjection * vec4(fsNdc, 1.0, 1.0);
    vec3 direction = normalize(farPoint.xyz / farPoint.w);

    float elevation = direction.y;
    vec3 horizon = vec3(0.62, 0.74, 0.88);
    vec3 zenith = vec3(0.24, 0.44, 0.78);
    vec3 groundBelow = vec3(0.16, 0.17, 0.2);
    vec3 sky;
    if (elevation >= 0.0)
    {
        sky = mix(horizon, zenith, pow(clamp(elevation, 0.0, 1.0), 0.55));
    }
    else
    {
        sky = mix(horizon, groundBelow, clamp(-elevation * 2.5, 0.0, 1.0));
    }

    // a soft warm glow around the sun so its position reads even before shadows land
    if (SunDirection.w > 0.5)
    {
        float glow = pow(max(dot(direction, -SunDirection.xyz), 0.0), 6.0);
        sky += SunColor.rgb * glow * 0.25;
    }

    OutColor = vec4(sky, 1.0);
}
