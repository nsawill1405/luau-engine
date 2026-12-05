using System.Numerics;

namespace LuauEngine.Rendering;

// the world is left-handed like Unity: +Y up, +Z forward, +X right. cameras look down their local +Z.
// projections map depth to 0..1 and clip-space Y points up; SceneRenderer corrects for backends that differ.
public sealed record RenderCamera(Matrix4x4 View, Matrix4x4 Projection, Vector3 Position)
{
    private const float RadiansPerDegree = MathF.PI / 180f;

    public static RenderCamera Perspective(
        Vector3 position,
        Quaternion rotation,
        float fieldOfViewDegrees,
        float aspectRatio,
        float nearClip,
        float farClip)
    {
        RequireClipRange(nearClip, farClip);
        if (fieldOfViewDegrees <= 0f || fieldOfViewDegrees >= 180f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(fieldOfViewDegrees),
                "Field of view must be between 0 and 180 degrees.");
        }

        RequirePositive(nameof(aspectRatio), aspectRatio);
        Matrix4x4 view = CreateView(position, rotation);
        float fieldOfViewRadians = fieldOfViewDegrees * RadiansPerDegree;
        Matrix4x4 projection = Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(
            fieldOfViewRadians,
            aspectRatio,
            nearClip,
            farClip);
        return new RenderCamera(view, projection, position);
    }

    public static RenderCamera Orthographic(
        Vector3 position,
        Quaternion rotation,
        float viewHeight,
        float aspectRatio,
        float nearClip,
        float farClip)
    {
        RequireClipRange(nearClip, farClip);
        RequirePositive(nameof(viewHeight), viewHeight);
        RequirePositive(nameof(aspectRatio), aspectRatio);
        Matrix4x4 view = CreateView(position, rotation);
        float viewWidth = viewHeight * aspectRatio;
        Matrix4x4 projection = Matrix4x4.CreateOrthographicLeftHanded(viewWidth, viewHeight, nearClip, farClip);
        return new RenderCamera(view, projection, position);
    }

    public static RenderCamera LookAt(
        Vector3 position,
        Vector3 target,
        float fieldOfViewDegrees,
        float aspectRatio,
        float nearClip,
        float farClip)
    {
        Vector3 toTarget = target - position;
        if (toTarget.LengthSquared() <= float.Epsilon)
        {
            throw new ArgumentException("Camera target must differ from the camera position.", nameof(target));
        }

        Vector3 forward = Vector3.Normalize(toTarget);
        float yaw = MathF.Atan2(forward.X, forward.Z);
        float pitch = -MathF.Asin(Math.Clamp(forward.Y, -1f, 1f));
        Quaternion rotation = Quaternion.CreateFromYawPitchRoll(yaw, pitch, 0f);
        return Perspective(position, rotation, fieldOfViewDegrees, aspectRatio, nearClip, farClip);
    }

    public static Vector3 ForwardOf(Quaternion rotation)
    {
        return Vector3.Transform(Vector3.UnitZ, rotation);
    }

    private static Matrix4x4 CreateView(Vector3 position, Quaternion rotation)
    {
        Vector3 forward = ForwardOf(rotation);
        Vector3 up = Vector3.Transform(Vector3.UnitY, rotation);
        Vector3 target = position + forward;
        return Matrix4x4.CreateLookAtLeftHanded(position, target, up);
    }

    private static void RequireClipRange(float nearClip, float farClip)
    {
        RequirePositive(nameof(nearClip), nearClip);
        if (farClip <= nearClip)
        {
            throw new ArgumentOutOfRangeException(nameof(farClip), "Far clip must be beyond the near clip.");
        }
    }

    private static void RequirePositive(string name, float value)
    {
        if (!float.IsFinite(value) || value <= 0f)
        {
            throw new ArgumentOutOfRangeException(name, name + " must be a positive finite number.");
        }
    }
}
