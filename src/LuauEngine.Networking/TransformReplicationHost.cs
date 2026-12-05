using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed class TransformReplicationHost
{
    private readonly NetworkHost _host;
    private uint _nextNetworkId = 1;
    private byte[]? _bindingPayload;

    public TransformReplicationHost(NetworkHost host)
    {
        _host = host;
        _host.PeerConnected += SendBindingToPeer;
    }

    public void BindScene(EcsWorld world)
    {
        var bindings = new List<NetworkEntityBinding>();
        foreach (var (entity, reference) in world.Query<SceneObjectReferenceComponent>())
        {
            if (!world.TryGetComponent(entity, out TransformComponent? _) ||
                !world.TryGetComponent(entity, out NetworkReplicationComponent? replication) ||
                !replication.ReplicateTransform)
            {
                continue;
            }

            if (!world.TryGetComponent(entity, out NetworkIdentityComponent? identity))
            {
                identity = new NetworkIdentityComponent(new NetworkEntityId(_nextNetworkId++));
                world.AddComponent(entity, identity);
            }

            bindings.Add(new NetworkEntityBinding(identity.NetworkId.Value, reference.SceneObjectId));
        }

        _bindingPayload = TransformReplicationMessages.WriteSceneBinding(bindings);
        _host.Broadcast(_bindingPayload);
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

    private void SendBindingToPeer(int peerId)
    {
        if (_bindingPayload != null)
        {
            _host.Send(peerId, _bindingPayload);
        }
    }
}
