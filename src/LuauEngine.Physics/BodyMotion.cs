namespace LuauEngine.Physics;

internal readonly record struct BodyMotion(bool UseGravity, float LinearDamping, float AngularDamping);
