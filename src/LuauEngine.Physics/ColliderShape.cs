using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Physics;

// dimensions are already multiplied by the transform scale
internal sealed record ColliderShape(ColliderShapeKind Kind, NumericsVector3 BoxSize, float Radius, float Length);
