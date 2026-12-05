using BepuPhysics;
using LuauEngine.Scene;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Physics;

// moves transforms into Bepu before a step and dynamic poses back out after it
internal sealed class TransformBridge
{
    private readonly Simulation _simulation;
    private readonly BodyRegistry _registry;

    public TransformBridge(Simulation simulation, BodyRegistry registry)
    {
        _simulation = simulation;
        _registry = registry;
    }

    public void PushTransforms(EcsWorld world, float deltaSeconds)
    {
        foreach (PhysicsBody body in _registry.Bodies)
        {
            TransformComponent transform = world.GetComponent<TransformComponent>(body.Entity);
            bool hasMoved = transform.Position != body.LastPosition ||
                transform.RotationDegrees != body.LastRotationDegrees;
            if (!hasMoved)
            {
                StopUnmovedKinematic(body);
                continue;
            }

            RigidPose target = PoseMath.ToBodyPose(
                transform.Position,
                transform.RotationDegrees,
                body.Definition.ScaledCenter);
            switch (body.Kind)
            {
                case BodyKind.Static:
                    StaticDescription description = new(target, body.Shape);
                    _simulation.Statics.ApplyDescription(body.StaticHandle, description);
                    break;
                case BodyKind.Kinematic:
                    MoveKinematicToward(body, target, deltaSeconds);
                    break;
                case BodyKind.Dynamic:
                    TeleportDynamic(body, target);
                    break;
            }

            body.LastPosition = transform.Position;
            body.LastRotationDegrees = transform.RotationDegrees;
        }
    }

    public void PullTransforms(EcsWorld world)
    {
        foreach (PhysicsBody body in _registry.Bodies)
        {
            if (body.Kind == BodyKind.Kinematic)
            {
                SnapKinematicToTarget(body);
                continue;
            }

            if (body.Kind != BodyKind.Dynamic)
            {
                continue;
            }

            BodyReference reference = _simulation.Bodies.GetBodyReference(body.BodyHandle);
            RigidPose pose = reference.Pose;
            Vector3 position = PoseMath.ToTransformPosition(pose, body.Definition.ScaledCenter);
            Vector3 rotationDegrees = Rotation.ToEulerDegrees(pose.Orientation);

            TransformComponent transform = world.GetComponent<TransformComponent>(body.Entity);
            transform.Position = position;
            transform.RotationDegrees = rotationDegrees;
            body.LastPosition = position;
            body.LastRotationDegrees = rotationDegrees;
        }
    }

    // kinematic bodies move by velocity so contacts see the motion and push dynamic bodies
    private void MoveKinematicToward(PhysicsBody body, RigidPose target, float deltaSeconds)
    {
        BodyReference reference = _simulation.Bodies.GetBodyReference(body.BodyHandle);
        RigidPose current = reference.Pose;
        NumericsVector3 linear = (target.Position - current.Position) / deltaSeconds;
        NumericsVector3 angular = PoseMath.AngularVelocityBetween(
            current.Orientation,
            target.Orientation,
            deltaSeconds);

        reference.Awake = true;
        reference.Velocity.Linear = linear;
        reference.Velocity.Angular = angular;
        body.PendingKinematicPose = target;
    }

    private void StopUnmovedKinematic(PhysicsBody body)
    {
        if (body.Kind != BodyKind.Kinematic)
        {
            return;
        }

        BodyReference reference = _simulation.Bodies.GetBodyReference(body.BodyHandle);
        reference.Velocity.Linear = NumericsVector3.Zero;
        reference.Velocity.Angular = NumericsVector3.Zero;
    }

    // velocity integration lands within float error of the target, so the pose is set exactly afterwards
    private void SnapKinematicToTarget(PhysicsBody body)
    {
        if (body.PendingKinematicPose is not RigidPose target)
        {
            return;
        }

        BodyReference reference = _simulation.Bodies.GetBodyReference(body.BodyHandle);
        reference.Pose = target;
        body.PendingKinematicPose = null;
    }

    private void TeleportDynamic(PhysicsBody body, RigidPose target)
    {
        BodyReference reference = _simulation.Bodies.GetBodyReference(body.BodyHandle);
        reference.Awake = true;
        reference.Pose = target;
    }
}
