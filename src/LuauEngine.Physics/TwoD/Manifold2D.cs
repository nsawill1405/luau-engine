namespace LuauEngine.Physics.TwoD;

// Normal points from the first shape to the second; bodies never rotate, so one contact point is enough
internal readonly record struct Manifold2D(Vec2 Normal, double Penetration, Vec2 Point);
