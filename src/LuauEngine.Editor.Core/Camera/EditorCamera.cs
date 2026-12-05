using LuauEngine.Rendering;
using Quaternion = System.Numerics.Quaternion;
using Vector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Core.Camera;

// the viewport's own orbit camera; it circles a target point and never touches the scene document
public sealed class EditorCamera
{
    public const double FieldOfViewDegrees = 60.0;
    public const double MinimumPitchDegrees = -89.0;
    public const double MaximumPitchDegrees = 89.0;
    public const double MinimumDistance = 0.5;
    public const double MaximumDistance = 500.0;
    public const double DefaultYawDegrees = 0.0;
    public const double DefaultPitchDegrees = 25.0;
    public const double DefaultDistance = 12.0;

    // each wheel step moves the camera 15 percent of the way towards the target
    public const double ZoomScalePerStep = 0.85;

    private const double RadiansPerDegree = Math.PI / 180.0;

    public EditorCamera()
    {
        Target = Vector3.Zero;
        YawDegrees = DefaultYawDegrees;
        PitchDegrees = DefaultPitchDegrees;
        Distance = DefaultDistance;
    }

    public event EventHandler? Changed;

    public Vector3 Target { get; private set; }

    public double YawDegrees { get; private set; }

    public double PitchDegrees { get; private set; }

    public double Distance { get; private set; }

    // same yaw then pitch order as scene transforms, so positive pitch tilts the view downwards
    public Quaternion Rotation
    {
        get
        {
            LuauEngine.Scene.Vector3 eulerDegrees = new(PitchDegrees, YawDegrees, 0.0);
            return LuauEngine.Scene.Rotation.FromEulerDegrees(eulerDegrees);
        }
    }

    public Vector3 Forward => RenderCamera.ForwardOf(Rotation);

    public Vector3 Right => Vector3.Transform(Vector3.UnitX, Rotation);

    public Vector3 Up => Vector3.Transform(Vector3.UnitY, Rotation);

    // the camera sits behind the target along its own forward axis
    public Vector3 Position
    {
        get
        {
            Vector3 offset = Forward * (float)Distance;
            return Target - offset;
        }
    }

    public void Orbit(double deltaYawDegrees, double deltaPitchDegrees)
    {
        double yaw = WrapDegrees(YawDegrees + deltaYawDegrees);
        double pitch = Math.Clamp(PitchDegrees + deltaPitchDegrees, MinimumPitchDegrees, MaximumPitchDegrees);
        YawDegrees = yaw;
        PitchDegrees = pitch;
        RaiseChanged();
    }

    // deltas are in units of the camera distance, so a pan feels the same zoomed in or out
    public void Pan(double deltaRight, double deltaUp)
    {
        Vector3 rightOffset = Right * (float)(deltaRight * Distance);
        Vector3 upOffset = Up * (float)(deltaUp * Distance);
        Target = Target + rightOffset + upOffset;
        RaiseChanged();
    }

    // positive steps (wheel away from you) move in, negative steps move out
    public void Zoom(double wheelSteps)
    {
        double scale = Math.Pow(ZoomScalePerStep, wheelSteps);
        Distance = ClampDistance(Distance * scale);
        RaiseChanged();
    }

    // keeps the viewing angle and backs off until a sphere of this radius fits the vertical field of view
    public void Frame(Vector3 center, double radius)
    {
        if (!double.IsFinite(radius) || radius <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(radius), "Frame radius must be a positive finite number.");
        }

        double halfFieldOfView = FieldOfViewDegrees * 0.5 * RadiansPerDegree;
        double fittingDistance = radius / Math.Sin(halfFieldOfView);
        Target = center;
        Distance = ClampDistance(fittingDistance);
        RaiseChanged();
    }

    public void Reset()
    {
        Target = Vector3.Zero;
        YawDegrees = DefaultYawDegrees;
        PitchDegrees = DefaultPitchDegrees;
        Distance = DefaultDistance;
        RaiseChanged();
    }

    // the viewport and the render tool both draw through this, with the same clip range as scene cameras
    public RenderCamera ToViewportCamera(int width, int height)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        float aspectRatio = (float)width / height;
        return ToRenderCamera(aspectRatio, SceneRenderExtractor.DefaultNearClip, SceneRenderExtractor.DefaultFarClip);
    }

    public RenderCamera ToRenderCamera(float aspectRatio, float nearClip, float farClip)
    {
        return RenderCamera.Perspective(
            Position,
            Rotation,
            (float)FieldOfViewDegrees,
            aspectRatio,
            nearClip,
            farClip);
    }

    private static double ClampDistance(double distance)
    {
        return Math.Clamp(distance, MinimumDistance, MaximumDistance);
    }

    // keeps yaw in (-180, 180] so it never grows without bound after many full turns
    private static double WrapDegrees(double degrees)
    {
        double wrapped = degrees % 360.0;
        if (wrapped > 180.0)
        {
            wrapped -= 360.0;
        }
        else if (wrapped <= -180.0)
        {
            wrapped += 360.0;
        }

        return wrapped;
    }

    private void RaiseChanged()
    {
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
