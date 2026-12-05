using BepuPhysics;
using BepuPhysics.Collidables;
using LuauEngine.Scene;

namespace LuauEngine.Physics;

// keeps one Bepu body or static per entity that has a transform and a collider
internal sealed class BodySynchronizer
{
    private const float SleepVelocityThreshold = 0.01f;

    private readonly Simulation _simulation;
    private readonly BodyRegistry _registry;

    public BodySynchronizer(Simulation simulation, BodyRegistry registry)
    {
        _simulation = simulation;
        _registry = registry;
    }

    // owner-authoritative replication forces specific entities into kinematic mode regardless of
    // their rigidbody type, so scripts and snapshots move them instead of the solver
    public Func<Entity, bool>? KinematicOverride { get; set; }

    public void Sync(EcsWorld world)
    {
        HashSet<Entity> entitiesWithColliders = new();
        foreach ((Entity entity, TransformComponent transform) in world.Query<TransformComponent>())
        {
            ColliderComponent? collider = BodyDefinitionReader.FindCollider(world, entity);
            world.TryGetComponent(entity, out RigidbodyComponent? rigidbody);
            if (collider == null)
            {
                if (rigidbody != null)
                {
                    throw new InvalidOperationException($"Entity {entity.Id} has a rigidbody but no collider.");
                }

                continue;
            }

            entitiesWithColliders.Add(entity);
            BodyDefinition definition = BodyDefinitionReader.Read(entity, transform, collider, rigidbody);
            if (KinematicOverride is not null && KinematicOverride(entity) && definition.Kind == BodyKind.Dynamic)
            {
                definition = definition with { Kind = BodyKind.Kinematic };
            }

            BodyMotion motion = BodyDefinitionReader.ReadMotion(entity, rigidbody);
            SyncEntity(entity, transform, definition, motion);
        }

        List<PhysicsBody> orphanedBodies = new();
        foreach (PhysicsBody body in _registry.Bodies)
        {
            if (!entitiesWithColliders.Contains(body.Entity))
            {
                orphanedBodies.Add(body);
            }
        }

        foreach (PhysicsBody body in orphanedBodies)
        {
            Remove(body);
        }
    }

    private void SyncEntity(Entity entity, TransformComponent transform, BodyDefinition definition, BodyMotion motion)
    {
        if (_registry.TryGet(entity, out PhysicsBody existing))
        {
            if (existing.Definition == definition)
            {
                if (existing.Kind != BodyKind.Static)
                {
                    _registry.SetMotion(existing, motion);
                }

                return;
            }

            Remove(existing);
        }

        PhysicsBody created = Create(entity, transform, definition);
        _registry.Add(created, motion);
    }

    private PhysicsBody Create(Entity entity, TransformComponent transform, BodyDefinition definition)
    {
        TypedIndex shape = ShapeFactory.Add(
            _simulation.Shapes,
            definition.Shape,
            definition.Mass,
            out BodyInertia inertia);
        if (definition.FreezeRotation)
        {
            // zero inverse inertia means no torque or contact can change the angular velocity
            inertia.InverseInertiaTensor = default;
        }

        RigidPose pose = PoseMath.ToBodyPose(transform.Position, transform.RotationDegrees, definition.ScaledCenter);
        CollidableReference collidable = AddToSimulation(definition.Kind, pose, shape, inertia);
        return new PhysicsBody(entity, definition, collidable, shape)
        {
            LastPosition = transform.Position,
            LastRotationDegrees = transform.RotationDegrees
        };
    }

    private CollidableReference AddToSimulation(BodyKind kind, RigidPose pose, TypedIndex shape, BodyInertia inertia)
    {
        if (kind == BodyKind.Static)
        {
            StaticDescription staticDescription = new(pose, shape);
            StaticHandle staticHandle = _simulation.Statics.Add(staticDescription);
            return new CollidableReference(staticHandle);
        }

        CollidableDescription collidableDescription = new(shape);
        BodyActivityDescription activity = new(SleepVelocityThreshold);
        if (kind == BodyKind.Kinematic)
        {
            BodyDescription kinematicDescription = BodyDescription.CreateKinematic(
                pose,
                collidableDescription,
                activity);
            BodyHandle kinematicHandle = _simulation.Bodies.Add(kinematicDescription);
            return new CollidableReference(CollidableMobility.Kinematic, kinematicHandle);
        }

        BodyDescription dynamicDescription = BodyDescription.CreateDynamic(
            pose,
            inertia,
            collidableDescription,
            activity);
        BodyHandle dynamicHandle = _simulation.Bodies.Add(dynamicDescription);
        return new CollidableReference(CollidableMobility.Dynamic, dynamicHandle);
    }

    private void Remove(PhysicsBody body)
    {
        if (body.Kind == BodyKind.Static)
        {
            _simulation.Statics.Remove(body.StaticHandle);
        }
        else
        {
            _simulation.Bodies.Remove(body.BodyHandle);
        }

        _simulation.Shapes.Remove(body.Shape);
        _registry.Remove(body);
    }
}
