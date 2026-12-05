using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Physics;

// everything that needs a new Bepu body when it changes
internal sealed record BodyDefinition(
    BodyKind Kind,
    ColliderShape Shape,
    NumericsVector3 ScaledCenter,
    float Mass,
    bool FreezeRotation,
    CollidableInfo Collidable);
