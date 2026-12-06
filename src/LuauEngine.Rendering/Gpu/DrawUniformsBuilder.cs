using System.Numerics;

namespace LuauEngine.Rendering;

internal static class DrawUniformsBuilder
{
    // fills the camera and light fields every draw shares; World, NormalMatrix and BaseColor are set per draw
    public static DrawUniforms BuildFrame(
        RenderCamera camera,
        RenderLights lights,
        Matrix4x4 clipCorrection,
        RenderCamera? shadowCamera,
        float shadowTexelSize)
    {
        int pointCount = Math.Min(lights.Points.Count, RenderLights.MaxPointLights);
        DrawUniforms uniforms = new()
        {
            View = camera.View,
            Projection = camera.Projection * clipCorrection,
            CameraPosition = new Vector4(camera.Position, 1f),
            AmbientColor = new Vector4(lights.AmbientColor, 1f),
            LightCounts = new Vector4(pointCount, 0f, 0f, 0f),
            TextureRect = new Vector4(0f, 0f, 1f, 1f)
        };

        if (shadowCamera is not null)
        {
            uniforms.LightView = shadowCamera.View;
            uniforms.LightProjection = shadowCamera.Projection * clipCorrection;
            uniforms.LightCounts.Y = 1f;
            uniforms.LightCounts.Z = shadowTexelSize;
        }

        if (lights.Sun is not null)
        {
            Vector3 direction = Vector3.Normalize(lights.Sun.Direction);
            Vector3 sunColor = lights.Sun.Color * lights.Sun.Intensity;
            uniforms.SunDirection = new Vector4(direction, 1f);
            uniforms.SunColor = new Vector4(sunColor, 1f);
        }

        for (int index = 0; index < pointCount; index++)
        {
            PointLight point = lights.Points[index];
            uniforms.PointPositions[index] = new Vector4(point.Position, point.Radius);
            uniforms.PointColors[index] = new Vector4(point.Color, point.Intensity);
        }

        int spotCount = Math.Min(lights.Spots.Count, RenderLights.MaxSpotLights);
        uniforms.LightCounts.W = spotCount;
        for (int index = 0; index < spotCount; index++)
        {
            SpotLight spot = lights.Spots[index];
            Vector3 direction = Vector3.Normalize(spot.Direction);
            Vector3 color = spot.Color * spot.Intensity;
            uniforms.SpotPositions[index] = new Vector4(spot.Position, spot.Radius);
            uniforms.SpotDirections[index] = new Vector4(direction, spot.InnerCos);
            uniforms.SpotColors[index] = new Vector4(color, spot.OuterCos);
        }

        return uniforms;
    }

    public static DrawUniforms ForObject(DrawUniforms frame, Matrix4x4 world, Vector4 baseColor)
    {
        if (!Matrix4x4.Invert(world, out Matrix4x4 inverseWorld))
        {
            throw new ArgumentException("A render world matrix cannot be inverted, check for a zero scale.");
        }

        DrawUniforms draw = frame;
        draw.World = world;
        draw.NormalMatrix = Matrix4x4.Transpose(inverseWorld);
        draw.BaseColor = baseColor;
        return draw;
    }

    // maps the engine's clip space (y up, depth 0..1) onto whatever the device actually uses
    public static Matrix4x4 ClipCorrection(bool isClipSpaceYInverted, bool isDepthRangeZeroToOne)
    {
        Matrix4x4 correction = Matrix4x4.Identity;
        if (isClipSpaceYInverted)
        {
            correction.M22 = -1f;
        }

        if (!isDepthRangeZeroToOne)
        {
            correction.M33 = 2f;
            correction.M43 = -1f;
        }

        return correction;
    }
}
