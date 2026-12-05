using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed class TransformReplicationHost
{
    private readonly NetworkHost _host;
    private readonly InputCommandQueue _inputQueue = new();
    private readonly NetworkSpawnRegistry _spawnRegistry;
    private readonly SnapshotChangeTracker _snapshotTracker;
    private readonly List<SceneObjectId> _destroyedSceneObjects = new();
    private uint _nextNetworkId = 1;
    private EcsWorld? _world;

    public TransformReplicationHost(NetworkHost host)
        : this(host, new NetworkSpawnRegistry(), new SnapshotSettings())
    {
    }

    public TransformReplicationHost(NetworkHost host, NetworkSpawnRegistry spawnRegistry)
        : this(host, spawnRegistry, new SnapshotSettings())
    {
    }

    public TransformReplicationHost(
        NetworkHost host,
        NetworkSpawnRegistry spawnRegistry,
        SnapshotSettings settings)
    {
        ArgumentNullException.ThrowIfNull(spawnRegistry);
        ArgumentNullException.ThrowIfNull(settings);
        _host = host;
        _spawnRegistry = spawnRegistry;
        _snapshotTracker = new SnapshotChangeTracker(settings);
        _host.PeerConnected += HandlePeerConnected;
        _host.PeerDisconnected += HandlePeerDisconnected;
        _host.MessageReceived += HandleMessageReceived;
    }

    public int RejectedInputCount { get; private set; }

    public SnapshotStats LastSnapshotStats { get; private set; } = new(0, true, 0, 0, 0);

    public void BindScene(EcsWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!ReferenceEquals(_world, world))
        {
            _destroyedSceneObjects.Clear();
        }

        _world = world;
        AssignNetworkIds(world);
        NetworkOwnership.AssignAvailableEntities(world, _host.PeerIds);
        BroadcastManifest(world);
    }

    public Entity Spawn(
        string spawnKey,
        Vector3 position,
        Vector3 rotationDegrees,
        int? ownerPeerId = null)
    {
        if (_world == null)
        {
            throw new InvalidOperationException("A scene must be bound before spawning replicated entities.");
        }

        if (ownerPeerId != null && !_host.PeerIds.Contains(ownerPeerId.Value))
        {
            throw new InvalidOperationException($"Network peer {ownerPeerId.Value} is not connected.");
        }

        var entity = _spawnRegistry.Instantiate(_world, spawnKey);
        var transform = _world.GetComponent<TransformComponent>(entity);
        transform.Position = position;
        transform.RotationDegrees = rotationDegrees;
        var identity = new NetworkIdentityComponent(new NetworkEntityId(_nextNetworkId++))
        {
            OwnerPeerId = ownerPeerId
        };
        _world.AddComponent(entity, identity);
        if (ownerPeerId == null)
        {
            NetworkOwnership.AssignAvailableEntities(_world, _host.PeerIds);
        }

        BroadcastManifest(_world);
        return entity;
    }

    public void Destroy(Entity entity)
    {
        if (_world == null)
        {
            throw new InvalidOperationException("A scene must be bound before destroying replicated entities.");
        }

        if (!_world.TryGetComponent(entity, out NetworkIdentityComponent? _))
        {
            throw new InvalidOperationException("Entity has no network identity.");
        }

        if (_world.TryGetComponent(entity, out SceneObjectReferenceComponent? reference) &&
            !_destroyedSceneObjects.Contains(reference.SceneObjectId))
        {
            _destroyedSceneObjects.Add(reference.SceneObjectId);
        }

        _world.DestroyEntity(entity);
        NetworkOwnership.AssignAvailableEntities(_world, _host.PeerIds);
        BroadcastManifest(_world);
    }

    public void SendSnapshot(EcsWorld world, uint tick)
    {
        var currentEntries = CollectSnapshotEntries(world);
        var (isKeyframe, entries) = _snapshotTracker.SelectEntries(tick, currentEntries);
        var packets = new List<byte[]>();
        if (_host.PeerIds.Count > 0)
        {
            var maxPayloadBytes = _host.GetMaxSequencedPayloadSize();
            packets.AddRange(TransformSnapshotMessages.WriteSnapshotPackets(tick, entries, maxPayloadBytes));
            foreach (var packet in packets)
            {
                _host.BroadcastSequenced(packet);
            }
        }

        var byteCount = 0;
        foreach (var packet in packets)
        {
            byteCount += packet.Length;
        }

        LastSnapshotStats = new SnapshotStats(
            tick,
            isKeyframe,
            entries.Count,
            packets.Count,
            byteCount);
    }

    public bool SendSnapshotIfDue(EcsWorld world, uint tick)
    {
        if (!_snapshotTracker.IsDue(tick))
        {
            return false;
        }

        var hasPeers = _host.PeerIds.Count > 0;
        SendSnapshot(world, tick);
        return hasPeers;
    }

    private static List<TransformSnapshotEntry> CollectSnapshotEntries(EcsWorld world)
    {
        var entries = new List<TransformSnapshotEntry>();
        foreach (var (entity, identity) in world.Query<NetworkIdentityComponent>())
        {
            if (!world.TryGetComponent(entity, out TransformComponent? transform) ||
                !world.TryGetComponent(entity, out NetworkReplicationComponent? replication) ||
                !replication.ReplicateTransform)
            {
                continue;
            }

            entries.Add(new TransformSnapshotEntry(
                identity.NetworkId.Value,
                transform.Position,
                transform.RotationDegrees,
                transform.Scale));
        }

        return entries.OrderBy(entry => entry.NetworkId).ToList();
    }

    public void ApplyQueuedInputs(EcsWorld world, Action<Entity, ClientInputCommand> applyInput)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(applyInput);
        foreach (var peerId in _inputQueue.PeerIds)
        {
            if (!_inputQueue.TryDequeue(peerId, out var command))
            {
                continue;
            }

            var ownedEntity = FindOwnedEntity(world, peerId);
            if (ownedEntity == null)
            {
                continue;
            }

            applyInput(ownedEntity.Value, command);
        }
    }

    private void HandlePeerConnected(int peerId)
    {
        _snapshotTracker.RequireKeyframe();
        _host.Send(peerId, TransformReplicationMessages.WriteWelcome(peerId));
        if (_world == null)
        {
            return;
        }

        NetworkOwnership.AssignAvailableEntities(_world, new[] { peerId });
        BroadcastManifest(_world);
    }

    private void HandlePeerDisconnected(int peerId)
    {
        _inputQueue.RemovePeer(peerId);
        if (_world == null)
        {
            return;
        }

        NetworkOwnership.ReleasePeer(_world, peerId);
        NetworkOwnership.AssignAvailableEntities(_world, _host.PeerIds);
        BroadcastManifest(_world);
    }

    private void HandleMessageReceived(int peerId, byte[] payload)
    {
        if (payload.Length == 0 || payload[0] != TransformReplicationMessages.InputCommandType)
        {
            return;
        }

        ClientInputCommand command;
        try
        {
            command = TransformReplicationMessages.ReadInputCommand(payload);
        }
        catch (NetworkReplicationException)
        {
            RejectedInputCount++;
            return;
        }

        if (!_inputQueue.TryEnqueue(peerId, command))
        {
            RejectedInputCount++;
        }
    }

    private void AssignNetworkIds(EcsWorld world)
    {
        foreach (var (entity, _) in world.Query<SceneObjectReferenceComponent>())
        {
            if (!IsReplicated(world, entity))
            {
                continue;
            }

            if (!world.TryGetComponent(entity, out NetworkIdentityComponent? identity))
            {
                identity = new NetworkIdentityComponent(new NetworkEntityId(_nextNetworkId++));
                world.AddComponent(entity, identity);
            }
        }
    }

    private void BroadcastManifest(EcsWorld world)
    {
        var manifest = NetworkEntityManifestBuilder.Build(world, _destroyedSceneObjects);
        _host.Broadcast(EntityManifestMessages.WriteEntityManifest(manifest));
    }

    private static bool IsReplicated(EcsWorld world, Entity entity)
    {
        return world.TryGetComponent(entity, out TransformComponent? _) &&
            world.TryGetComponent(entity, out NetworkReplicationComponent? replication) &&
            replication.ReplicateTransform;
    }

    private static Entity? FindOwnedEntity(EcsWorld world, int peerId)
    {
        Entity? ownedEntity = null;
        var lowestNetworkId = uint.MaxValue;
        foreach (var (entity, identity) in world.Query<NetworkIdentityComponent>())
        {
            if (identity.OwnerPeerId != peerId)
            {
                continue;
            }

            if (ownedEntity == null || identity.NetworkId.Value < lowestNetworkId)
            {
                ownedEntity = entity;
                lowestNetworkId = identity.NetworkId.Value;
            }
        }

        return ownedEntity;
    }
}
