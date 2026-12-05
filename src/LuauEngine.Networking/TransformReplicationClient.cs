using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed class TransformReplicationClient
{
    private readonly NetworkClient _client;
    private readonly List<NetworkEntityBinding> _bindings = new();
    private readonly Dictionary<uint, Entity> _entities = new();
    private EcsWorld? _world;
    private uint? _latestTick;
    private uint _nextInputSequence;

    public TransformReplicationClient(NetworkClient client)
    {
        _client = client;
        _client.MessageReceived += HandleMessage;
        _client.Disconnected += HandleDisconnected;
    }

    public event Action<uint>? SnapshotApplied;

    public uint? LatestTick => _latestTick;

    public int? LocalPeerId { get; private set; }

    public uint? OwnedNetworkId { get; private set; }

    public void AttachWorld(EcsWorld world)
    {
        _world = world;
        ApplyBindings();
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

        if (payload[0] == TransformReplicationMessages.SceneBindingType)
        {
            _bindings.Clear();
            _bindings.AddRange(TransformReplicationMessages.ReadSceneBinding(payload));
            ApplyBindings();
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

    private void ApplyBindings()
    {
        _entities.Clear();
        if (_world != null)
        {
            foreach (var binding in _bindings)
            {
                ApplyBinding(binding);
            }
        }

        UpdateOwnedNetworkId();
    }

    private void ApplyBinding(NetworkEntityBinding binding)
    {
        if (_world == null)
        {
            return;
        }

        foreach (var (entity, reference) in _world.Query<SceneObjectReferenceComponent>())
        {
            if (reference.SceneObjectId != binding.SceneObjectId)
            {
                continue;
            }

            if (!_world.TryGetComponent(entity, out NetworkIdentityComponent? identity))
            {
                identity = new NetworkIdentityComponent(new NetworkEntityId(binding.NetworkId))
                {
                    OwnerPeerId = binding.OwnerPeerId
                };
                _world.AddComponent(entity, identity);
            }
            else
            {
                identity.NetworkId = new NetworkEntityId(binding.NetworkId);
                identity.OwnerPeerId = binding.OwnerPeerId;
            }

            _entities[binding.NetworkId] = entity;
        }
    }

    private void UpdateOwnedNetworkId()
    {
        OwnedNetworkId = null;
        if (LocalPeerId == null)
        {
            return;
        }

        foreach (var binding in _bindings)
        {
            if (binding.OwnerPeerId != LocalPeerId)
            {
                continue;
            }

            if (OwnedNetworkId == null || binding.NetworkId < OwnedNetworkId.Value)
            {
                OwnedNetworkId = binding.NetworkId;
            }
        }
    }

    private void HandleDisconnected()
    {
        LocalPeerId = null;
        OwnedNetworkId = null;
        _nextInputSequence = 0;
    }
}
