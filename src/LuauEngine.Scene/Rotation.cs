using NumericsQuaternion = System.Numerics.Quaternion;

namespace LuauEngine.Scene;

// Euler angles are degrees applied Z (roll), then X (pitch), then Y (yaw),
// which matches Quaternion.CreateFromYawPitchRoll(yaw: Y, pitch: X, roll: Z).
public static class Rotation
{
    private const double DegreesPerRadian = 180.0 / Math.PI;

    // past this the pitch is within about 0.08 degrees of straight up or down
    private const double GimbalLockSine = 0.999999;

    public static NumericsQuaternion FromEulerDegrees(Vector3 degrees)
    {
        float yaw = (float)(degrees.Y / DegreesPerRadian);
        float pitch = (float)(degrees.X / DegreesPerRadian);
        float roll = (float)(degrees.Z / DegreesPerRadian);
        return NumericsQuaternion.CreateFromYawPitchRoll(yaw, pitch, roll);
    }

    public static Vector3 ToEulerDegrees(NumericsQuaternion rotation)
    {
        NumericsQuaternion unit = NumericsQuaternion.Normalize(rotation);
        double x = unit.X;
        double y = unit.Y;
        double z = unit.Z;
        double w = unit.W;

        double sinPitch = 2.0 * ((w * x) - (y * z));
        double clampedSinPitch = Math.Clamp(sinPitch, -1.0, 1.0);
        double pitch = Math.Asin(clampedSinPitch);
        if (Math.Abs(clampedSinPitch) > GimbalLockSine)
        {
            return ToGimbalLockedEulerDegrees(clampedSinPitch, y, w);
        }

        double yawSine = 2.0 * ((w * y) + (x * z));
        double yawCosine = 1.0 - (2.0 * ((x * x) + (y * y)));
        double yaw = Math.Atan2(yawSine, yawCosine);

        double rollSine = 2.0 * ((w * z) + (x * y));
        double rollCosine = 1.0 - (2.0 * ((x * x) + (z * z)));
        double roll = Math.Atan2(rollSine, rollCosine);

        return new Vector3(pitch * DegreesPerRadian, yaw * DegreesPerRadian, roll * DegreesPerRadian);
    }

    // at pitch +-90 yaw and roll spin around the same axis, so all of it goes into yaw and roll is zero
    private static Vector3 ToGimbalLockedEulerDegrees(double sinPitch, double y, double w)
    {
        double pitchDegrees = 90.0 * Math.Sign(sinPitch);
        double yawDegrees = 2.0 * Math.Atan2(y, w) * DegreesPerRadian;
        if (yawDegrees > 180.0)
        {
            yawDegrees -= 360.0;
        }
        else if (yawDegrees <= -180.0)
        {
            yawDegrees += 360.0;
        }

        return new Vector3(pitchDegrees, yawDegrees, 0.0);
    }
}
