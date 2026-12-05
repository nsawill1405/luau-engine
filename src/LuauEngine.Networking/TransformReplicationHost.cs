using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed class TransformReplicationHost
{
    private readonly NetworkHost _host;
    private readonly InputCommandQueue _inputQueue = new();
    private uint _nextNetworkId = 1;
    private EcsWorld? _world;

    public TransformReplicationHost(NetworkHost host)
    {
        _host = host;
        _host.PeerConnected += HandlePeerConnected;
        _host.PeerDisconnected += HandlePeerDisconnected;
        _host.MessageReceived += HandleMessageReceived;
    }

    public int RejectedInputCount { get; private set; }

    public void BindScene(EcsWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
        AssignNetworkIds(world);
        NetworkOwnership.AssignAvailableEntities(world, _host.PeerIds);
        BroadcastBindings(world);
    }

    public void SendSnapshot(EcsWorld world, uint tick)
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

        _host.BroadcastSequenced(TransformReplicationMessages.WriteSnapshot(tick, entries));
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
        _host.Send(peerId, TransformReplicationMessages.WriteWelcome(peerId));
        if (_world == null)
        {
            return;
        }

        NetworkOwnership.AssignAvailableEntities(_world, new[] { peerId });
        BroadcastBindings(_world);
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
        BroadcastBindings(_world);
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

    private void BroadcastBindings(EcsWorld world)
    {
        var bindings = new List<NetworkEntityBinding>();
        foreach (var (entity, reference) in world.Query<SceneObjectReferenceComponent>())
        {
            if (!IsReplicated(world, entity) ||
                !world.TryGetComponent(entity, out NetworkIdentityComponent? identity))
            {
                continue;
            }

            bindings.Add(new NetworkEntityBinding(
                identity.NetworkId.Value,
                reference.SceneObjectId,
                identity.OwnerPeerId));
        }

        _host.Broadcast(TransformReplicationMessages.WriteSceneBinding(bindings));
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
