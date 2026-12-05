using LuauEngine.Scene;

namespace LuauEngine.Networking;

internal sealed class ClientManifestReconciler
{
    private readonly NetworkSpawnRegistry _spawnRegistry;
    private readonly Dictionary<uint, Entity> _entities = new();
    private readonly Dictionary<uint, Entity> _spawnedEntities = new();
    private EcsWorld? _world;

    public ClientManifestReconciler(NetworkSpawnRegistry spawnRegistry)
    {
        ArgumentNullException.ThrowIfNull(spawnRegistry);
        _spawnRegistry = spawnRegistry;
    }

    public event Action<Entity, uint>? EntitySpawned;

    public event Action<uint>? EntityDestroyed;

    public bool HasWorld => _world != null;

    public EcsWorld? World => _world;

    public void AttachWorld(EcsWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
        _spawnedEntities.Clear();
    }

    public Entity? GetEntity(uint networkId)
    {
        if (_world == null || !_entities.TryGetValue(networkId, out var entity))
        {
            return null;
        }

        return entity;
    }

    public TransformComponent? GetTransform(uint networkId)
    {
        if (_world == null || !_entities.TryGetValue(networkId, out var entity))
        {
            return null;
        }

        _world.TryGetComponent(entity, out TransformComponent? transform);
        return transform;
    }

    public void Reconcile(NetworkEntityManifest? manifest)
    {
        if (_world == null || manifest == null)
        {
            _entities.Clear();
            return;
        }

        DestroySceneEntities(_world, manifest);
        var sceneEntities = ApplySceneBindings(_world, manifest);
        ReconcileSpawnedEntities(_world, manifest);
        RebuildEntityMap(sceneEntities);
    }

    public void ClearSession()
    {
        if (_world != null)
        {
            var networkIds = _spawnedEntities.Keys.OrderBy(networkId => networkId).ToList();
            foreach (var networkId in networkIds)
            {
                var entity = _spawnedEntities[networkId];
                if (_world.Entities.Contains(entity))
                {
                    _world.DestroyEntity(entity);
                }

                EntityDestroyed?.Invoke(networkId);
            }
        }

        _spawnedEntities.Clear();
        _entities.Clear();
    }

    // lets go of the session entities without destroying them because a resumed host now owns them
    public void ForgetSession()
    {
        _spawnedEntities.Clear();
        _entities.Clear();
    }

    private void DestroySceneEntities(EcsWorld world, NetworkEntityManifest manifest)
    {
        var destroyedSceneObjects = new HashSet<SceneObjectId>(manifest.DestroyedSceneObjects);
        if (destroyedSceneObjects.Count == 0)
        {
            return;
        }

        var sceneEntities = world.Query<SceneObjectReferenceComponent>().ToList();
        foreach (var (entity, reference) in sceneEntities)
        {
            if (destroyedSceneObjects.Contains(reference.SceneObjectId))
            {
                world.DestroyEntity(entity);
            }
        }
    }

    private Dictionary<uint, Entity> ApplySceneBindings(EcsWorld world, NetworkEntityManifest manifest)
    {
        var entitiesByNetworkId = new Dictionary<uint, Entity>();
        var sceneEntities = world.Query<SceneObjectReferenceComponent>().ToList();
        foreach (var binding in manifest.SceneBindings)
        {
            foreach (var (entity, reference) in sceneEntities)
            {
                if (reference.SceneObjectId != binding.SceneObjectId)
                {
                    continue;
                }

                if (!world.TryGetComponent(entity, out NetworkIdentityComponent? identity))
                {
                    identity = new NetworkIdentityComponent(new NetworkEntityId(binding.NetworkId))
                    {
                        OwnerPeerId = binding.OwnerPeerId
                    };
                    world.AddComponent(entity, identity);
                }
                else
                {
                    identity.NetworkId = new NetworkEntityId(binding.NetworkId);
                    identity.OwnerPeerId = binding.OwnerPeerId;
                }

                entitiesByNetworkId[binding.NetworkId] = entity;
            }
        }

        return entitiesByNetworkId;
    }

    private void ReconcileSpawnedEntities(EcsWorld world, NetworkEntityManifest manifest)
    {
        var manifestNetworkIds = new HashSet<uint>();
        foreach (var entry in manifest.SpawnedEntities)
        {
            manifestNetworkIds.Add(entry.NetworkId);
            if (_spawnedEntities.TryGetValue(entry.NetworkId, out var existingEntity))
            {
                var identity = world.GetComponent<NetworkIdentityComponent>(existingEntity);
                identity.OwnerPeerId = entry.OwnerPeerId;
                continue;
            }

            var entity = _spawnRegistry.Instantiate(world, entry.SpawnKey);
            var transform = world.GetComponent<TransformComponent>(entity);
            transform.Position = entry.Position;
            transform.RotationDegrees = entry.RotationDegrees;
            transform.Scale = entry.Scale;
            world.AddComponent(entity, new NetworkIdentityComponent(new NetworkEntityId(entry.NetworkId))
            {
                OwnerPeerId = entry.OwnerPeerId
            });
            _spawnedEntities.Add(entry.NetworkId, entity);
            EntitySpawned?.Invoke(entity, entry.NetworkId);
        }

        var staleNetworkIds = _spawnedEntities.Keys
            .Where(networkId => !manifestNetworkIds.Contains(networkId))
            .OrderBy(networkId => networkId)
            .ToList();
        foreach (var networkId in staleNetworkIds)
        {
            var entity = _spawnedEntities[networkId];
            if (world.Entities.Contains(entity))
            {
                world.DestroyEntity(entity);
            }

            _spawnedEntities.Remove(networkId);
            EntityDestroyed?.Invoke(networkId);
        }
    }

    private void RebuildEntityMap(IReadOnlyDictionary<uint, Entity> sceneEntities)
    {
        _entities.Clear();
        foreach (var (networkId, entity) in sceneEntities)
        {
            _entities[networkId] = entity;
        }

        foreach (var (networkId, entity) in _spawnedEntities)
        {
            _entities[networkId] = entity;
        }
    }
}
