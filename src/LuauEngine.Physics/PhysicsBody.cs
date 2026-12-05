using BepuPhysics;
using BepuPhysics.Collidables;
using LuauEngine.Scene;

namespace LuauEngine.Physics;

internal sealed class PhysicsBody
{
    public PhysicsBody(Entity entity, BodyDefinition definition, CollidableReference collidable, TypedIndex shape)
    {
        Entity = entity;
        Definition = definition;
        Collidable = collidable;
        Shape = shape;
    }

    public Entity Entity { get; }

    public BodyDefinition Definition { get; }

    public CollidableReference Collidable { get; }

    public TypedIndex Shape { get; }

    public BodyKind Kind => Definition.Kind;

    public BodyHandle BodyHandle => Collidable.BodyHandle;

    public StaticHandle StaticHandle => Collidable.StaticHandle;

    // the transform values physics last read or wrote, used to spot changes made by game code
    public Vector3 LastPosition { get; set; }

    public Vector3 LastRotationDegrees { get; set; }

    public RigidPose? PendingKinematicPose { get; set; }
}
