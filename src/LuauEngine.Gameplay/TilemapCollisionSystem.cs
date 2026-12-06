using LuauEngine.Runtime;
using LuauEngine.Scene;

namespace LuauEngine.Gameplay;

// materialises nonzero tilemap cells as static 2D collider entities inside the throwaway play world.
// 2D physics already ignores rotation, so generated colliders follow the same axis-aligned contract.
public sealed class TilemapCollisionSystem : IGameSystem
{
    private readonly Dictionary<Entity, List<Entity>> generatedByTilemap = new();
    private readonly Dictionary<Entity, int> signatures = new();

    public void Start(GameContext context)
    {
        Sync(context.World);
    }

    public void FixedUpdate(GameContext context, double fixedDeltaSeconds)
    {
        Sync(context.World);
    }

    public void Update(GameContext context, double deltaSeconds)
    {
    }

    public void Stop(GameContext context)
    {
        foreach (List<Entity> generated in generatedByTilemap.Values)
        {
            foreach (Entity entity in generated)
            {
                context.World.DestroyEntity(entity);
            }
        }

        generatedByTilemap.Clear();
        signatures.Clear();
    }

    private void Sync(EcsWorld world)
    {
        HashSet<Entity> activeTilemaps = new();
        foreach ((Entity entity, TilemapComponent tilemap) in world.Query<TilemapComponent>())
        {
            activeTilemaps.Add(entity);
            if (!world.TryGetComponent(entity, out TransformComponent? transform) || !tilemap.CollisionEnabled)
            {
                RemoveGenerated(world, entity);
                continue;
            }

            int signature = Signature(tilemap, transform);
            if (signatures.TryGetValue(entity, out int existing) && existing == signature)
            {
                continue;
            }

            RemoveGenerated(world, entity);
            List<Entity> generated = CreateColliders(world, entity, tilemap, transform);
            generatedByTilemap[entity] = generated;
            signatures[entity] = signature;
        }

        List<Entity> orphaned = generatedByTilemap.Keys.Where(entity => !activeTilemaps.Contains(entity)).ToList();
        foreach (Entity entity in orphaned)
        {
            RemoveGenerated(world, entity);
        }
    }

    private static List<Entity> CreateColliders(
        EcsWorld world,
        Entity owner,
        TilemapComponent tilemap,
        TransformComponent transform)
    {
        List<Entity> generated = new();
        double centerX = (tilemap.Width - 1) * 0.5;
        double centerY = (tilemap.Height - 1) * 0.5;
        string ownerName = world.TryGetComponent(owner, out NameComponent? name) ? name.Value : "entity " + owner.Id;
        for (int y = 0; y < tilemap.Height; y++)
        {
            for (int x = 0; x < tilemap.Width; x++)
            {
                if (tilemap.GetTile(x, y) == 0)
                {
                    continue;
                }

                double localX = (x - centerX) * tilemap.CellSize * transform.Scale.X;
                double localY = (y - centerY) * tilemap.CellSize * transform.Scale.Y;
                Entity cell = world.CreateEntity();
                world.AddComponent(cell, new NameComponent(ownerName + " tile " + x + "," + y));
                world.AddComponent(cell, new TransformComponent
                {
                    Position = new Vector3(
                        transform.Position.X + localX,
                        transform.Position.Y + localY,
                        transform.Position.Z),
                    Scale = new Vector3(Math.Abs(transform.Scale.X), Math.Abs(transform.Scale.Y), 1.0)
                });
                world.AddComponent(cell, new BoxCollider2DComponent
                {
                    Size = new Vector2(tilemap.CellSize, tilemap.CellSize),
                    Layer = tilemap.CollisionLayer,
                    CollidesWith = tilemap.CollisionMask
                });
                world.AddComponent(cell, new Rigidbody2DComponent { BodyType = RigidbodyType.Static });
                generated.Add(cell);
            }
        }

        return generated;
    }

    private void RemoveGenerated(EcsWorld world, Entity owner)
    {
        if (!generatedByTilemap.Remove(owner, out List<Entity>? generated))
        {
            signatures.Remove(owner);
            return;
        }

        foreach (Entity entity in generated)
        {
            world.DestroyEntity(entity);
        }

        signatures.Remove(owner);
    }

    private static int Signature(TilemapComponent tilemap, TransformComponent transform)
    {
        unchecked
        {
            int hash = 17;
            hash = (hash * 31) + tilemap.Width;
            hash = (hash * 31) + tilemap.Height;
            hash = (hash * 31) + tilemap.CellSize.GetHashCode();
            hash = (hash * 31) + tilemap.TilesVersion;
            hash = (hash * 31) + tilemap.CollisionLayer;
            hash = (hash * 31) + tilemap.CollisionMask.GetHashCode();
            hash = (hash * 31) + tilemap.CollisionEnabled.GetHashCode();
            hash = (hash * 31) + transform.Position.GetHashCode();
            hash = (hash * 31) + transform.Scale.GetHashCode();
            return hash;
        }
    }
}
