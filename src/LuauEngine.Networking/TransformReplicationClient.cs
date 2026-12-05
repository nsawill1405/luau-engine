using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed class TransformReplicationClient
{
    private readonly NetworkClient _client;
    private readonly NetworkSpawnRegistry _spawnRegistry;
    private readonly Dictionary<uint, Entity> _entities = new();
    private readonly Dictionary<uint, Entity> _spawnedEntities = new();
    private EcsWorld? _world;
    private NetworkEntityManifest? _manifest;
    private uint? _latestTick;
    private uint _nextInputSequence;

    public TransformReplicationClient(NetworkClient client)
        : this(client, new NetworkSpawnRegistry())
    {
    }

    public TransformReplicationClient(NetworkClient client, NetworkSpawnRegistry spawnRegistry)
    {
        ArgumentNullException.ThrowIfNull(spawnRegistry);
        _client = client;
        _spawnRegistry = spawnRegistry;
        _client.MessageReceived += HandleMessage;
        _client.Disconnected += HandleDisconnected;
    }

    public event Action<uint>? SnapshotApplied;

    public event Action<Entity, uint>? EntitySpawned;

    public event Action<uint>? EntityDestroyed;

    public uint? LatestTick => _latestTick;

    public int? LocalPeerId { get; private set; }

    public uint? OwnedNetworkId { get; private set; }

    public void AttachWorld(EcsWorld world)
    {
        _world = world;
        _spawnedEntities.Clear();
        ReconcileManifest();
    }

    public void SendInput(Vector3 movement)
    {
        if (!_client.IsConnected)
        {
            throw new InvalidOperationException("The network client is not connected.");
        }

        if (!InputMovement.IsFinite(movement))
        {
            throw new ArgumentException("Input movement must be finite.", nameof(movement));
        }

        _nextInputSequence++;
        var command = new ClientInputCommand(_nextInputSequence, InputMovement.Clamp(movement));
        _client.SendSequenced(TransformReplicationMessages.WriteInputCommand(command));
    }

    private void HandleMessage(byte[] payload)
    {
        if (payload.Length == 0)
        {
            return;
        }

        if (payload[0] == TransformReplicationMessages.EntityManifestType)
        {
            _manifest = TransformReplicationMessages.ReadEntityManifest(payload);
            ReconcileManifest();
            return;
        }

        if (payload[0] == TransformReplicationMessages.WelcomeType)
        {
            LocalPeerId = TransformReplicationMessages.ReadWelcome(payload);
            UpdateOwnedNetworkId();
            return;
        }

        if (payload[0] != TransformReplicationMessages.SnapshotType || _world == null)
        {
            return;
        }

        var (tick, entries) = TransformReplicationMessages.ReadSnapshot(payload);
        foreach (var entry in entries)
        {
            if (!_entities.TryGetValue(entry.NetworkId, out var entity) ||
                !_world.TryGetComponent(entity, out TransformComponent? transform))
            {
                continue;
            }

            transform.Position = entry.Position;
            transform.RotationDegrees = entry.RotationDegrees;
            transform.Scale = entry.Scale;
        }

        _latestTick = tick;
        SnapshotApplied?.Invoke(tick);
    }

    private void ReconcileManifest()
    {
        if (_world == null || _manifest == null)
        {
            _entities.Clear();
            UpdateOwnedNetworkId();
            return;
        }

        DestroySceneEntities(_world, _manifest);
        var sceneEntities = ApplySceneBindings(_world, _manifest);
        ReconcileSpawnedEntities(_world, _manifest);
        RebuildEntityMap(sceneEntities);
        UpdateOwnedNetworkId();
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

    private void UpdateOwnedNetworkId()
    {
        OwnedNetworkId = null;
        if (LocalPeerId == null || _manifest == null)
        {
            return;
        }

        foreach (var binding in _manifest.SceneBindings)
        {
            ConsiderOwnedBinding(binding.NetworkId, binding.OwnerPeerId);
        }

        foreach (var entry in _manifest.SpawnedEntities)
        {
            ConsiderOwnedBinding(entry.NetworkId, entry.OwnerPeerId);
        }
    }

    private void ConsiderOwnedBinding(uint networkId, int? ownerPeerId)
    {
        if (ownerPeerId != LocalPeerId)
        {
            return;
        }

        if (OwnedNetworkId == null || networkId < OwnedNetworkId.Value)
        {
            OwnedNetworkId = networkId;
        }
    }

    private void HandleDisconnected()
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
        _manifest = null;
        LocalPeerId = null;
        OwnedNetworkId = null;
        _nextInputSequence = 0;
    }
}
