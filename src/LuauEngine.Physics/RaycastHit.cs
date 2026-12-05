using LuauEngine.Scene;

namespace LuauEngine.Physics;

public readonly record struct RaycastHit(Entity Entity, Vector3 Point, Vector3 Normal, double Distance);
