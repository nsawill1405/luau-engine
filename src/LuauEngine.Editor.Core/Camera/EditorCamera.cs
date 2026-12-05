using LuauEngine.Rendering;
using Matrix4x4 = System.Numerics.Matrix4x4;
using Quaternion = System.Numerics.Quaternion;
using Vector4 = System.Numerics.Vector4;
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

    // snaps the orbit angles directly while keeping Target and Distance unchanged
    public void SetViewAngles(double yawDegrees, double pitchDegrees)
    {
        double yaw = WrapDegrees(yawDegrees);
        double pitch = Math.Clamp(pitchDegrees, MinimumPitchDegrees, MaximumPitchDegrees);
        YawDegrees = yaw;
        PitchDegrees = pitch;
        RaiseChanged();
    }

    // shortest signed turn in (-180, 180] from one yaw angle to another
    public static double ShortestAngleDelta(double fromDegrees, double toDegrees)
    {
        return WrapDegrees(toDegrees - fromDegrees);
    }

    // first-person look: the camera stays where it is and only its view direction turns,
    // so the target swings around the camera instead of the camera circling the target
    public void Look(double deltaYawDegrees, double deltaPitchDegrees)
    {
        Vector3 position = Position;
        double yaw = WrapDegrees(YawDegrees + deltaYawDegrees);
        double pitch = Math.Clamp(PitchDegrees + deltaPitchDegrees, MinimumPitchDegrees, MaximumPitchDegrees);
        YawDegrees = yaw;
        PitchDegrees = pitch;
        Target = position + Forward * (float)Distance;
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

    // zooms while keeping the world point under the cursor anchored, the way studio does:
    // the camera slides sideways after the zoom so that point stays on the same pixel
    public void ZoomAt(double wheelSteps, Ray3 cursorRay)
    {
        Vector3 forward = Forward;
        Vector3 targetBefore = Target;
        Vector3? anchor = null;
        float denominator = Vector3.Dot(cursorRay.Direction, forward);
        if (Math.Abs(denominator) > 1e-6f)
        {
            float depth = Vector3.Dot(targetBefore - cursorRay.Origin, forward) / denominator;
            if (depth > 0.0f)
            {
                anchor = cursorRay.Origin + cursorRay.Direction * depth;
            }
        }

        Zoom(wheelSteps);
        if (anchor is null)
        {
            return;
        }

        Vector3 toAnchor = anchor.Value - Position;
        float along = Vector3.Dot(toAnchor, cursorRay.Direction);
        Vector3 lateral = toAnchor - cursorRay.Direction * along;
        Target = Target + lateral;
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

    // translates the whole camera through the world; used by the fly keys
    public void Move(Vector3 worldOffset)
    {
        if (worldOffset == Vector3.Zero)
        {
            return;
        }

        Target = Target + worldOffset;
        RaiseChanged();
    }

    // builds a world-space ray for a viewport pixel, for picking and drag planes
    public Ray3 ScreenPointToRay(double x, double y, double viewportWidth, double viewportHeight)
    {
        if (viewportWidth <= 0.0 || viewportHeight <= 0.0)
        {
            return new Ray3(Position, Forward);
        }

        float aspectRatio = (float)(viewportWidth / viewportHeight);
        RenderCamera camera = ToRenderCamera(
            aspectRatio,
            SceneRenderExtractor.DefaultNearClip,
            SceneRenderExtractor.DefaultFarClip);
        Matrix4x4 viewProjection = camera.View * camera.Projection;
        if (!Matrix4x4.Invert(viewProjection, out Matrix4x4 inverse))
        {
            return new Ray3(Position, Forward);
        }

        float ndcX = (float)(x / viewportWidth * 2.0 - 1.0);
        float ndcY = (float)(1.0 - y / viewportHeight * 2.0);
        Vector4 nearPoint = Vector4.Transform(new Vector4(ndcX, ndcY, 0.0f, 1.0f), inverse);
        Vector4 farPoint = Vector4.Transform(new Vector4(ndcX, ndcY, 1.0f, 1.0f), inverse);
        Vector3 near = new(nearPoint.X / nearPoint.W, nearPoint.Y / nearPoint.W, nearPoint.Z / nearPoint.W);
        Vector3 far = new(farPoint.X / farPoint.W, farPoint.Y / farPoint.W, farPoint.Z / farPoint.W);
        Vector3 direction = Vector3.Normalize(far - near);
        return new Ray3(near, direction);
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
