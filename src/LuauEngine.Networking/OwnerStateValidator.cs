using LuauEngine.Scene;

namespace LuauEngine.Networking;

// pure validation of owner-authoritative state updates: how far may an entity travel between two
// accepted updates, measured in host fixed steps so a stalling client cannot teleport by waiting
public sealed class OwnerStateValidator
{
    public const double SlackMeters = 0.5;

    private readonly double _fixedStepSeconds;

    public OwnerStateValidator(double fixedStepSeconds)
    {
        if (!double.IsFinite(fixedStepSeconds) || fixedStepSeconds <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(fixedStepSeconds), "The fixed step must be finite and positive.");
        }

        _fixedStepSeconds = fixedStepSeconds;
    }

    public static bool IsFinite(Vector3 value)
    {
        return double.IsFinite(value.X) && double.IsFinite(value.Y) && double.IsFinite(value.Z);
    }

    public static bool IsFinite(OwnerState state)
    {
        return IsFinite(state.Position) && IsFinite(state.RotationDegrees) && IsFinite(state.LinearVelocity);
    }

    // maximum travel since the last accepted update; at least one host step is always granted
    public double AllowedTravel(double maxOwnerSpeed, int hostStepsSinceLastAccepted)
    {
        int steps = Math.Max(1, hostStepsSinceLastAccepted);
        return maxOwnerSpeed * steps * _fixedStepSeconds + SlackMeters;
    }

    // clamps an over-limit position onto the segment from the last accepted position, preserving
    // the direction of travel; returns null when the update is within limits
    public Vector3? ClampPosition(Vector3 lastAcceptedPosition, Vector3 position, double allowedTravel)
    {
        double offsetX = position.X - lastAcceptedPosition.X;
        double offsetY = position.Y - lastAcceptedPosition.Y;
        double offsetZ = position.Z - lastAcceptedPosition.Z;
        double distance = Math.Sqrt((offsetX * offsetX) + (offsetY * offsetY) + (offsetZ * offsetZ));
        if (distance <= allowedTravel)
        {
            return null;
        }

        if (distance <= 1e-9)
        {
            return lastAcceptedPosition;
        }

        double scale = allowedTravel / distance;
        return new Vector3(
            lastAcceptedPosition.X + (offsetX * scale),
            lastAcceptedPosition.Y + (offsetY * scale),
            lastAcceptedPosition.Z + (offsetZ * scale));
    }
}
