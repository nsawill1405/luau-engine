using LuauEngine.Scene;

namespace LuauEngine.Physics.TwoD;

// moves transform changes into bodies before a step and dynamic positions back out after it; Z is never touched
internal sealed class Transform2DBridge
{
    private readonly Body2DStore _store;

    public Transform2DBridge(Body2DStore store)
    {
        _store = store;
    }

    public void PushTransforms(EcsWorld world, double deltaSeconds)
    {
        foreach (Body2D body in _store.Bodies)
        {
            TransformComponent transform = world.GetComponent<TransformComponent>(body.Entity);
            Vec2 target = Vec2.FromXY(transform.Position);
            bool hasMoved = target != body.LastPosition;
            if (body.Kind == BodyKind.Kinematic)
            {
                MoveKinematicToward(body, target, hasMoved, deltaSeconds);
            }
            else if (hasMoved)
            {
                body.Position = target;
            }

            body.LastPosition = target;
        }
    }

    public void PullTransforms(EcsWorld world)
    {
        foreach (Body2D body in _store.Bodies)
        {
            if (body.Kind == BodyKind.Kinematic)
            {
                SnapKinematicToTarget(body);
                continue;
            }

            if (!body.IsDynamic)
            {
                continue;
            }

            TransformComponent transform = world.GetComponent<TransformComponent>(body.Entity);
            Vector3 current = transform.Position;
            transform.Position = new Vector3(body.Position.X, body.Position.Y, current.Z);
            body.LastPosition = body.Position;
        }
    }

    // kinematic bodies move by velocity so contacts see the motion and push dynamic bodies
    private static void MoveKinematicToward(Body2D body, Vec2 target, bool hasMoved, double deltaSeconds)
    {
        if (!hasMoved)
        {
            body.Velocity = Vec2.Zero;
            return;
        }

        body.Velocity = (target - body.Position) / deltaSeconds;
        body.PendingKinematicTarget = target;
    }

    // velocity integration lands within rounding error of the target, so the position is set exactly afterwards
    private static void SnapKinematicToTarget(Body2D body)
    {
        if (body.PendingKinematicTarget is not Vec2 target)
        {
            return;
        }

        body.Position = target;
        body.PendingKinematicTarget = null;
    }
}
