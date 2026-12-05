using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed class TransformReplicationClient
{
    private readonly NetworkClient _client;
    private readonly List<NetworkEntityBinding> _bindings = new();
    private readonly Dictionary<uint, Entity> _entities = new();
    private EcsWorld? _world;
    private uint? _latestTick;

    public TransformReplicationClient(NetworkClient client)
    {
        _client = client;
        _client.MessageReceived += HandleMessage;
    }

    public event Action<uint>? SnapshotApplied;

    public uint? LatestTick => _latestTick;

    public void AttachWorld(EcsWorld world)
    {
        _world = world;
        _entities.Clear();
        ApplyBindings();
    }

    private void HandleMessage(byte[] payload)
    {
        if (payload.Length == 0 || _world == null)
        {
            return;
        }

        if (payload[0] == TransformReplicationMessages.SceneBindingType)
        {
            _bindings.Clear();
            _bindings.AddRange(TransformReplicationMessages.ReadSceneBinding(payload));
            ApplyBindings();
            return;
        }

        if (payload[0] != TransformReplicationMessages.SnapshotType)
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

    private void ApplyBindings()
    {
        if (_world == null)
        {
            return;
        }

        foreach (var binding in _bindings)
        {
            foreach (var (entity, reference) in _world.Query<SceneObjectReferenceComponent>())
            {
                if (reference.SceneObjectId != binding.SceneObjectId)
                {
                    continue;
                }

                if (!_world.TryGetComponent(entity, out NetworkIdentityComponent? identity))
                {
                    _world.AddComponent(entity, new NetworkIdentityComponent(new NetworkEntityId(binding.NetworkId)));
                }
                else
                {
                    identity.NetworkId = new NetworkEntityId(binding.NetworkId);
                }

                _entities[binding.NetworkId] = entity;
            }
        }
    }
}
