using LuauEngine.Scene;

namespace LuauEngine.Physics.TwoD;

// everything read from the collider and rigidbody components; InverseMass is zero for static and kinematic bodies
internal sealed record Body2DDefinition(
    BodyKind Kind,
    Shape2D Shape,
    Vec2 ScaledOffset,
    double InverseMass,
    double GravityScale,
    double LinearDamping,
    double Friction,
    double Bounciness,
    int Layer,
    uint CollidesWith,
    bool IsTrigger);
