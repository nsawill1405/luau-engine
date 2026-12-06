using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed partial class TransformReplicationHost
{
    private readonly TimeProvider _timeProvider;
    private readonly INetworkHostTransport _host;
    private readonly HostInputProcessor _inputProcessor = new();
    private readonly NetworkSpawnRegistry _spawnRegistry;
    private readonly SnapshotBroadcaster _snapshotBroadcaster;
    private readonly List<SceneObjectId> _destroyedSceneObjects = new();
    private uint _nextNetworkId = 1;
    private EcsWorld? _world;

    public TransformReplicationHost(INetworkHostTransport host)
        : this(host, new NetworkSpawnRegistry(), new SnapshotSettings())
    {
    }

    public TransformReplicationHost(INetworkHostTransport host, NetworkSpawnRegistry spawnRegistry)
        : this(host, spawnRegistry, new SnapshotSettings())
    {
    }

    public TransformReplicationHost(
        INetworkHostTransport host,
        NetworkSpawnRegistry spawnRegistry,
        SnapshotSettings settings,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(spawnRegistry);
        ArgumentNullException.ThrowIfNull(settings);
        _timeProvider = timeProvider ?? TimeProvider.System;
        _host = host;
        _spawnRegistry = spawnRegistry;
        _snapshotBroadcaster = new SnapshotBroadcaster(host, settings);
        _host.PeerConnected += HandlePeerConnected;
        _host.PeerDisconnected += HandlePeerDisconnected;
        _host.MessageReceived += HandleMessageReceived;
    }

    public int RejectedInputCount => _inputProcessor.RejectedInputCount;

    public int DroppedInputCount => _inputProcessor.DroppedInputCount;

    public SnapshotStats LastSnapshotStats => _snapshotBroadcaster.LastSnapshotStats;

    public void BindScene(EcsWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!ReferenceEquals(_world, world))
        {
            _destroyedSceneObjects.Clear();
        }

        _world = world;
        AssignNetworkIds(world);
        NetworkOwnership.AssignAvailableEntities(world, _host.PeerIds, ReservedNetworkIds);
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
            NetworkOwnership.AssignAvailableEntities(_world, _host.PeerIds, ReservedNetworkIds);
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
        NetworkOwnership.AssignAvailableEntities(_world, _host.PeerIds, ReservedNetworkIds);
        BroadcastManifest(_world);
    }

    public void SendSnapshot(EcsWorld world, uint tick)
    {
        _hostTick = tick;
        _snapshotBroadcaster.SendSnapshot(
            world,
            tick,
            peerId => _inputProcessor.GetLastProcessedInput(peerId) ?? 0);
    }

    public bool SendSnapshotIfDue(EcsWorld world, uint tick)
    {
        if (!_snapshotBroadcaster.IsDue(tick))
        {
            return false;
        }

        _hostTick = tick;
        PruneOwnerStateTracking(world);

        var hasPeers = _host.PeerIds.Count > 0;
        SendSnapshot(world, tick);
        return hasPeers;
    }

    // engine-owned diff carrier: game code decides which keys changed, networking just ships them
    public void SendSharedStateToAll(IReadOnlyDictionary<string, SharedStateValue> diff)
    {
        _host.Broadcast(SharedStateMessages.Write(diff));
    }

    public void SendSharedStateTo(int peerId, IReadOnlyDictionary<string, SharedStateValue> fullState)
    {
        _host.Send(peerId, SharedStateMessages.Write(fullState));
    }

    // reliable script-state replication: diffs to everyone, full copies to late joiners
    public void SendScriptStateToAll(IReadOnlyList<ScriptInstanceStateUpdate> updates)
    {
        _host.Broadcast(ScriptStateMessages.Write(updates));
    }

    public void SendScriptStateTo(int peerId, IReadOnlyList<ScriptInstanceStateUpdate> fullState)
    {
        _host.Send(peerId, ScriptStateMessages.Write(fullState));
    }

    public void ApplyQueuedInputs(EcsWorld world, Action<Entity, ClientInputCommand> applyInput)
    {
        _inputProcessor.ApplyQueuedInputs(world, applyInput);
    }

    public uint? GetLastProcessedInput(int peerId)
    {
        return _inputProcessor.GetLastProcessedInput(peerId);
    }

    private void HandlePeerConnected(int peerId)
    {
        _snapshotBroadcaster.RequireKeyframe();
        _host.Send(peerId, TransformReplicationMessages.WriteWelcome(peerId));
        TrackJoinedPeer(peerId);
        if (_world == null)
        {
            return;
        }

        RestoreMemberOwnership(_world, peerId);
        NetworkOwnership.AssignAvailableEntities(_world, new[] { peerId }, ReservedNetworkIds);
        BroadcastManifest(_world);
    }

    private void HandlePeerDisconnected(int peerId, NetworkDisconnectReason reason)
    {
        _inputProcessor.RemovePeer(peerId);
        TrackDepartedPeer(peerId);
        if (_world == null)
        {
            return;
        }

        NetworkOwnership.ReleasePeer(_world, peerId);
        NetworkOwnership.AssignAvailableEntities(_world, _host.PeerIds, ReservedNetworkIds);
        BroadcastManifest(_world);
    }

    private void HandleMessageReceived(int peerId, byte[] payload)
    {
        if (TryHandleOwnerStateMessage(peerId, payload))
        {
            return;
        }

        _inputProcessor.HandleMessage(peerId, payload);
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
}
