using LuauEngine.Scene;

namespace LuauEngine.Physics;

public sealed record PhysicsSettings(Vector3 Gravity, int VelocityIterations = 8, int SubstepCount = 1)
{
    public static PhysicsSettings Default { get; } = new(new Vector3(0.0, -9.81, 0.0));

    public void Validate()
    {
        bool isGravityFinite = double.IsFinite(Gravity.X) && double.IsFinite(Gravity.Y) && double.IsFinite(Gravity.Z);
        if (!isGravityFinite)
        {
            throw new ArgumentException("Physics gravity must be finite.");
        }

        if (VelocityIterations < 1)
        {
            throw new ArgumentException($"Physics velocity iterations must be at least 1, got {VelocityIterations}.");
        }

        if (SubstepCount < 1)
        {
            throw new ArgumentException($"Physics substep count must be at least 1, got {SubstepCount}.");
        }
    }
}
