using LuauEngine.Scene;

namespace LuauEngine.Physics.TwoD;

// Position is the transform position on the XY plane; the collider sits at Position + ScaledOffset
internal sealed class Body2D
{
    public Body2D(Entity entity, Body2DDefinition definition, Vec2 position)
    {
        Entity = entity;
        Definition = definition;
        Position = position;
        LastPosition = position;
    }

    public Entity Entity { get; }

    public Body2DDefinition Definition { get; set; }

    public Vec2 Position { get; set; }

    public Vec2 Velocity { get; set; }

    // the transform position written or read at the last step, used to spot game code moving the transform
    public Vec2 LastPosition { get; set; }

    public Vec2? PendingKinematicTarget { get; set; }

    public BodyKind Kind => Definition.Kind;

    public bool IsDynamic => Definition.Kind == BodyKind.Dynamic;

    public Vec2 Center => Position + Definition.ScaledOffset;

    public Aabb2D Bounds => Definition.Shape.BoundsAt(Center);
}
