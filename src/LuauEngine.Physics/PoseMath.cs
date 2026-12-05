using BepuPhysics;
using LuauEngine.Scene;
using NumericsQuaternion = System.Numerics.Quaternion;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Physics;

internal static class PoseMath
{
    public static NumericsVector3 ToNumerics(Vector3 value)
    {
        return new NumericsVector3((float)value.X, (float)value.Y, (float)value.Z);
    }

    public static Vector3 ToEngine(NumericsVector3 value)
    {
        return new Vector3(value.X, value.Y, value.Z);
    }

    // the collider center is an offset in the object's local space, so the body sits at position + rotated center
    public static RigidPose ToBodyPose(Vector3 position, Vector3 rotationDegrees, NumericsVector3 scaledCenter)
    {
        NumericsQuaternion orientation = Rotation.FromEulerDegrees(rotationDegrees);
        NumericsVector3 worldCenterOffset = NumericsVector3.Transform(scaledCenter, orientation);
        NumericsVector3 bodyPosition = ToNumerics(position) + worldCenterOffset;
        return new RigidPose(bodyPosition, orientation);
    }

    public static Vector3 ToTransformPosition(RigidPose pose, NumericsVector3 scaledCenter)
    {
        NumericsVector3 worldCenterOffset = NumericsVector3.Transform(scaledCenter, pose.Orientation);
        NumericsVector3 transformPosition = pose.Position - worldCenterOffset;
        return ToEngine(transformPosition);
    }

    public static NumericsVector3 AngularVelocityBetween(
        NumericsQuaternion from,
        NumericsQuaternion to,
        float deltaSeconds)
    {
        NumericsQuaternion delta = NumericsQuaternion.Normalize(to * NumericsQuaternion.Conjugate(from));
        if (delta.W < 0.0f)
        {
            delta = NumericsQuaternion.Negate(delta);
        }

        NumericsVector3 axisTimesSine = new(delta.X, delta.Y, delta.Z);
        float sineOfHalfAngle = axisTimesSine.Length();
        if (sineOfHalfAngle <= 0.0f)
        {
            return NumericsVector3.Zero;
        }

        float angle = 2.0f * MathF.Atan2(sineOfHalfAngle, delta.W);
        NumericsVector3 axis = axisTimesSine / sineOfHalfAngle;
        return axis * (angle / deltaSeconds);
    }
}
