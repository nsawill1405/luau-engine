namespace LuauEngine.Physics.TwoD;

// one solid contact for a substep; impulses accumulate over the velocity iterations
internal sealed class Contact2D
{
    public Contact2D(Body2D first, Body2D second, Vec2 normal, double friction, double bounciness)
    {
        First = first;
        Second = second;
        Normal = normal;
        Friction = friction;
        Bounciness = bounciness;
    }

    public Body2D First { get; }

    public Body2D Second { get; }

    public Vec2 Normal { get; }

    public double Friction { get; }

    public double Bounciness { get; }

    public double InverseMassSum { get; set; }

    public double TargetNormalSpeed { get; set; }

    public double NormalImpulse { get; set; }

    public double TangentImpulse { get; set; }
}
