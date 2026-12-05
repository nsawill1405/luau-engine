using LuauEngine.Scene;

namespace LuauEngine.Physics.TwoD;

public readonly record struct RaycastHit2D(Entity Entity, Vector2 Point, Vector2 Normal, double Distance);
