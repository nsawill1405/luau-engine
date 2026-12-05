using LuauEngine.Scene;

namespace LuauEngine.Networking;

public static class InputMovement
{
    private const double MaxMagnitude = 1.0;

    public static bool IsFinite(Vector3 movement)
    {
        return double.IsFinite(movement.X) &&
            double.IsFinite(movement.Y) &&
            double.IsFinite(movement.Z);
    }

    public static Vector3 Clamp(Vector3 movement)
    {
        if (!IsFinite(movement))
        {
            return movement;
        }

        var largestComponent = Math.Max(
            Math.Abs(movement.X),
            Math.Max(Math.Abs(movement.Y), Math.Abs(movement.Z)));
        if (largestComponent == 0.0)
        {
            return movement;
        }

        var scaledX = movement.X / largestComponent;
        var scaledY = movement.Y / largestComponent;
        var scaledZ = movement.Z / largestComponent;
        var scaledMagnitudeSquared = scaledX * scaledX +
            scaledY * scaledY +
            scaledZ * scaledZ;
        var scaledMagnitude = Math.Sqrt(scaledMagnitudeSquared);
        if (largestComponent * scaledMagnitude <= MaxMagnitude)
        {
            return movement;
        }

        return new Vector3(
            scaledX / scaledMagnitude,
            scaledY / scaledMagnitude,
            scaledZ / scaledMagnitude);
    }
}
