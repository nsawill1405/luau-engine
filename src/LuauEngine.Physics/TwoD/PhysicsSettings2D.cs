using LuauEngine.Scene;

namespace LuauEngine.Physics.TwoD;

public sealed record PhysicsSettings2D(Vector2 Gravity, int VelocityIterations = 8, int SubstepCount = 1)
{
    public static PhysicsSettings2D Default { get; } = new(new Vector2(0.0, -9.81));

    public void Validate()
    {
        bool isGravityFinite = double.IsFinite(Gravity.X) && double.IsFinite(Gravity.Y);
        if (!isGravityFinite)
        {
            throw new ArgumentException("2D physics gravity must be finite.");
        }

        if (VelocityIterations < 1)
        {
            throw new ArgumentException(
                $"2D physics velocity iterations must be at least 1, got {VelocityIterations}.");
        }

        if (SubstepCount < 1)
        {
            throw new ArgumentException($"2D physics substep count must be at least 1, got {SubstepCount}.");
        }
    }
}
