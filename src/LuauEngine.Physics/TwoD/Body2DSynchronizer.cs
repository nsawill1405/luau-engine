using LuauEngine.Scene;

namespace LuauEngine.Physics.TwoD;

// keeps one body per entity that has a transform and a 2D collider
internal sealed class Body2DSynchronizer
{
    private readonly Body2DStore _store;

    public Body2DSynchronizer(Body2DStore store)
    {
        _store = store;
    }

    // owner-authoritative replication forces specific entities into kinematic mode regardless of
    // their rigidbody type
    public Func<Entity, bool>? KinematicOverride { get; set; }

    public void Sync(EcsWorld world)
    {
        HashSet<Entity> entitiesWithColliders = new();
        foreach ((Entity entity, TransformComponent transform) in world.Query<TransformComponent>())
        {
            Collider2DComponent? collider = Body2DReader.FindCollider(world, entity);
            world.TryGetComponent(entity, out Rigidbody2DComponent? rigidbody);
            if (collider == null)
            {
                if (rigidbody != null)
                {
                    throw new InvalidOperationException($"Entity {entity.Id} has a 2D rigidbody but no 2D collider.");
                }

                continue;
            }

            entitiesWithColliders.Add(entity);
            Body2DDefinition definition = Body2DReader.Read(entity, transform, collider, rigidbody);
            if (KinematicOverride is not null && KinematicOverride(entity) && definition.Kind == BodyKind.Dynamic)
            {
                definition = definition with { Kind = BodyKind.Kinematic };
            }

            SyncEntity(entity, transform, definition);
        }

        List<Body2D> orphanedBodies = new();
        foreach (Body2D body in _store.Bodies)
        {
            if (!entitiesWithColliders.Contains(body.Entity))
            {
                orphanedBodies.Add(body);
            }
        }

        foreach (Body2D body in orphanedBodies)
        {
            _store.Remove(body);
        }
    }

    // unlike 3D, a changed definition updates the body in place, so tweaking friction keeps the velocity
    private void SyncEntity(Entity entity, TransformComponent transform, Body2DDefinition definition)
    {
        if (_store.TryGet(entity, out Body2D existing))
        {
            if (existing.Definition == definition)
            {
                return;
            }

            existing.Definition = definition;
            if (!existing.IsDynamic)
            {
                existing.Velocity = Vec2.Zero;
            }

            return;
        }

        Vec2 position = Vec2.FromXY(transform.Position);
        Body2D created = new(entity, definition, position);
        _store.Add(created);
    }
}
