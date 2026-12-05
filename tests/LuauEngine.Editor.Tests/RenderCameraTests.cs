using System.Numerics;
using LuauEngine.Rendering;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class RenderCameraTests
{
    private const float FieldOfView = 60f;
    private const float Aspect = 16f / 9f;
    private const float Near = 0.1f;
    private const float Far = 100f;

    [Fact]
    public void PointInFrontProjectsInsideClipSpace()
    {
        RenderCamera camera = ForwardCamera();

        Vector3 ndc = ProjectToNdc(camera, new Vector3(0f, 0f, 5f), out float clipW);

        Assert.True(clipW > 0f);
        Assert.InRange(ndc.X, -1f, 1f);
        Assert.InRange(ndc.Y, -1f, 1f);
        Assert.True(ndc.Z > 0f && ndc.Z < 1f, "Depth was " + ndc.Z + ".");
    }

    [Fact]
    public void PointBehindCameraIsNotInFront()
    {
        RenderCamera camera = ForwardCamera();

        ProjectToNdc(camera, new Vector3(0f, 0f, -5f), out float clipW);

        Assert.True(clipW < 0f);
    }

    [Fact]
    public void PointAboveCameraProjectsToUpperHalf()
    {
        RenderCamera camera = ForwardCamera();

        Vector3 ndc = ProjectToNdc(camera, new Vector3(0f, 1f, 5f), out float _);

        // the renderer asks Veldrid for clip-space Y pointing up on every backend
        Assert.True(ndc.Y > 0f);
    }

    [Fact]
    public void PositiveXProjectsToRightHalfInTheLeftHandedWorld()
    {
        RenderCamera camera = ForwardCamera();

        Vector3 ndc = ProjectToNdc(camera, new Vector3(1f, 0f, 5f), out float clipW);

        Assert.True(clipW > 0f);
        Assert.True(ndc.X > 0f, "World +X landed at clip x " + ndc.X + ".");
    }

    [Fact]
    public void RotatedCameraLooksAlongItsForward()
    {
        Quaternion yawRight = Quaternion.CreateFromYawPitchRoll(MathF.PI / 2f, 0f, 0f);
        RenderCamera camera = RenderCamera.Perspective(Vector3.Zero, yawRight, FieldOfView, Aspect, Near, Far);

        Vector3 forward = RenderCamera.ForwardOf(yawRight);
        Vector3 ndc = ProjectToNdc(camera, forward * 5f, out float clipW);

        Assert.True(clipW > 0f);
        Assert.Equal(0f, ndc.X, 3);
        Assert.Equal(0f, ndc.Y, 3);
    }

    [Fact]
    public void LookAtCentersTheTarget()
    {
        Vector3 position = new(0f, 4f, -8f);
        RenderCamera camera = RenderCamera.LookAt(position, Vector3.Zero, FieldOfView, Aspect, Near, Far);

        Vector3 ndc = ProjectToNdc(camera, Vector3.Zero, out float clipW);

        Assert.True(clipW > 0f);
        Assert.Equal(0f, ndc.X, 3);
        Assert.Equal(0f, ndc.Y, 3);
    }

    [Fact]
    public void OrthographicKeepsDepthInRange()
    {
        RenderCamera camera = RenderCamera.Orthographic(Vector3.Zero, Quaternion.Identity, 10f, Aspect, Near, Far);

        Vector3 ndc = ProjectToNdc(camera, new Vector3(2f, 2f, 50f), out float _);

        Assert.InRange(ndc.X, -1f, 1f);
        Assert.InRange(ndc.Y, -1f, 1f);
        Assert.True(ndc.Z > 0f && ndc.Z < 1f);
    }

    [Fact]
    public void InvalidClipRangeThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RenderCamera.Perspective(Vector3.Zero, Quaternion.Identity, FieldOfView, Aspect, 1f, 0.5f));
    }

    private static RenderCamera ForwardCamera()
    {
        return RenderCamera.Perspective(Vector3.Zero, Quaternion.Identity, FieldOfView, Aspect, Near, Far);
    }

    private static Vector3 ProjectToNdc(RenderCamera camera, Vector3 worldPoint, out float clipW)
    {
        Matrix4x4 viewProjection = camera.View * camera.Projection;
        Vector4 clip = Vector4.Transform(new Vector4(worldPoint, 1f), viewProjection);
        clipW = clip.W;
        return new Vector3(clip.X / clip.W, clip.Y / clip.W, clip.Z / clip.W);
    }
}
