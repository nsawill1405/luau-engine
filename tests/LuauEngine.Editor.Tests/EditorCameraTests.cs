using System.Numerics;
using LuauEngine.Editor.Core.Camera;
using LuauEngine.Rendering;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class EditorCameraTests
{
    private const float Aspect = 16f / 9f;
    private const float Near = 0.1f;
    private const float Far = 1000f;
    private const float Tolerance = 0.001f;

    [Fact]
    public void DefaultViewSitsBehindAndAboveTheOriginLookingAtIt()
    {
        EditorCamera camera = new();

        Vector3 position = camera.Position;
        Vector3 toTarget = Vector3.Normalize(camera.Target - position);

        Assert.True(position.Z < 0f, "Camera z was " + position.Z + ".");
        Assert.True(position.Y > 0f, "Camera y was " + position.Y + ".");
        Assert.Equal(0f, position.X, 3);
        Assert.Equal((float)EditorCamera.DefaultDistance, position.Length(), 3);
        Assert.True(Vector3.Dot(toTarget, camera.Forward) > 1f - Tolerance);
    }

    [Fact]
    public void OrbitChangesYawAndPitchAndClampsPitch()
    {
        EditorCamera camera = new();
        int changeCount = 0;
        camera.Changed += (_, _) => changeCount += 1;

        camera.Orbit(30.0, 10.0);

        Assert.Equal(30.0, camera.YawDegrees, 6);
        Assert.Equal(EditorCamera.DefaultPitchDegrees + 10.0, camera.PitchDegrees, 6);

        camera.Orbit(0.0, 500.0);
        Assert.Equal(EditorCamera.MaximumPitchDegrees, camera.PitchDegrees, 6);

        camera.Orbit(0.0, -1000.0);
        Assert.Equal(EditorCamera.MinimumPitchDegrees, camera.PitchDegrees, 6);
        Assert.Equal(3, changeCount);
    }

    [Fact]
    public void OrbitKeepsTheTargetAndDistance()
    {
        EditorCamera camera = new();

        camera.Orbit(75.0, -15.0);

        Vector3 offset = camera.Position - camera.Target;
        Assert.Equal(Vector3.Zero, camera.Target);
        Assert.Equal((float)EditorCamera.DefaultDistance, offset.Length(), 3);
    }

    [Fact]
    public void PanMovesTheTargetAlongTheCameraRight()
    {
        EditorCamera camera = new();

        camera.Pan(0.5, 0.0);

        Vector3 expected = Vector3.UnitX * (float)(0.5 * EditorCamera.DefaultDistance);
        Assert.Equal(Vector3.UnitX.X, camera.Right.X, 3);
        Assert.Equal(expected.X, camera.Target.X, 3);
        Assert.Equal(0f, camera.Target.Y, 3);
        Assert.Equal(0f, camera.Target.Z, 3);
    }

    [Fact]
    public void PanUpMovesTheTargetAlongTheCameraUp()
    {
        EditorCamera camera = new();

        camera.Pan(0.0, 0.25);

        Vector3 expected = camera.Up * (float)(0.25 * EditorCamera.DefaultDistance);
        Assert.Equal(expected.X, camera.Target.X, 3);
        Assert.Equal(expected.Y, camera.Target.Y, 3);
        Assert.Equal(expected.Z, camera.Target.Z, 3);
        Assert.True(camera.Target.Y > 0f);
    }

    [Fact]
    public void ZoomIsMultiplicativeAndClamped()
    {
        EditorCamera camera = new();

        camera.Zoom(1.0);
        Assert.Equal(EditorCamera.DefaultDistance * EditorCamera.ZoomScalePerStep, camera.Distance, 6);

        camera.Zoom(-1.0);
        Assert.Equal(EditorCamera.DefaultDistance, camera.Distance, 6);

        camera.Zoom(100.0);
        Assert.Equal(EditorCamera.MinimumDistance, camera.Distance, 6);

        camera.Zoom(-200.0);
        Assert.Equal(EditorCamera.MaximumDistance, camera.Distance, 6);
    }

    [Fact]
    public void FrameFitsTheSphereInTheFieldOfViewAndKeepsTheAngle()
    {
        EditorCamera camera = new();
        camera.Orbit(40.0, 5.0);
        Vector3 center = new(3f, 1f, -2f);

        camera.Frame(center, 4.0);

        double halfFieldOfView = EditorCamera.FieldOfViewDegrees * 0.5 * Math.PI / 180.0;
        double expectedDistance = 4.0 / Math.Sin(halfFieldOfView);
        Assert.Equal(center, camera.Target);
        Assert.Equal(expectedDistance, camera.Distance, 6);
        Assert.Equal(40.0, camera.YawDegrees, 6);
        Assert.Equal(EditorCamera.DefaultPitchDegrees + 5.0, camera.PitchDegrees, 6);
    }

    [Fact]
    public void FrameRejectsANonPositiveRadius()
    {
        EditorCamera camera = new();

        Assert.Throws<ArgumentOutOfRangeException>(() => camera.Frame(Vector3.Zero, 0.0));
    }

    [Fact]
    public void ResetRestoresTheDefaultView()
    {
        EditorCamera camera = new();
        camera.Orbit(90.0, 20.0);
        camera.Pan(1.0, 1.0);
        camera.Zoom(3.0);

        camera.Reset();

        Assert.Equal(Vector3.Zero, camera.Target);
        Assert.Equal(EditorCamera.DefaultYawDegrees, camera.YawDegrees, 6);
        Assert.Equal(EditorCamera.DefaultPitchDegrees, camera.PitchDegrees, 6);
        Assert.Equal(EditorCamera.DefaultDistance, camera.Distance, 6);
    }

    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(135.0, 40.0)]
    [InlineData(-60.0, -30.0)]
    public void TargetProjectsToTheClipCentre(double yawDegrees, double pitchDegrees)
    {
        EditorCamera camera = new();
        camera.Pan(0.3, -0.2);
        camera.Orbit(yawDegrees, pitchDegrees - EditorCamera.DefaultPitchDegrees);

        RenderCamera renderCamera = camera.ToRenderCamera(Aspect, Near, Far);
        Matrix4x4 viewProjection = renderCamera.View * renderCamera.Projection;
        Vector4 clip = Vector4.Transform(new Vector4(camera.Target, 1f), viewProjection);

        Assert.True(clip.W > 0f);
        Assert.Equal(0f, clip.X / clip.W, 3);
        Assert.Equal(0f, clip.Y / clip.W, 3);
        Assert.Equal(camera.Position, renderCamera.Position);
    }

    [Fact]
    public void PositiveXStaysOnTheRightOfTheDefaultView()
    {
        EditorCamera camera = new();

        RenderCamera renderCamera = camera.ToViewportCamera(1280, 720);
        Matrix4x4 viewProjection = renderCamera.View * renderCamera.Projection;
        Vector4 clip = Vector4.Transform(new Vector4(1f, 0f, 0f, 1f), viewProjection);

        Assert.True(clip.X / clip.W > 0f);
    }
}
