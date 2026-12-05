using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed class TransformReplicationClient
{
    private readonly NetworkClient _client;
    private readonly ClientManifestReconciler _manifestReconciler;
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
        _manifestReconciler = new ClientManifestReconciler(spawnRegistry);
        _manifestReconciler.EntitySpawned += (entity, networkId) => EntitySpawned?.Invoke(entity, networkId);
        _manifestReconciler.EntityDestroyed += networkId => EntityDestroyed?.Invoke(networkId);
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
        _manifestReconciler.AttachWorld(world);
        _manifestReconciler.Reconcile(_manifest);
        UpdateOwnedNetworkId();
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
            _manifest = EntityManifestMessages.ReadEntityManifest(payload);
            _manifestReconciler.Reconcile(_manifest);
            UpdateOwnedNetworkId();
            return;
        }

        if (payload[0] == TransformReplicationMessages.WelcomeType)
        {
            LocalPeerId = TransformReplicationMessages.ReadWelcome(payload);
            UpdateOwnedNetworkId();
            return;
        }

        if (payload[0] != TransformReplicationMessages.SnapshotType || !_manifestReconciler.HasWorld)
        {
            return;
        }

        var (tick, entries) = TransformSnapshotMessages.ReadSnapshot(payload);
        foreach (var entry in entries)
        {
            var transform = _manifestReconciler.GetTransform(entry.NetworkId);
            if (transform == null)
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
        _manifestReconciler.ClearSession();
        _manifest = null;
        LocalPeerId = null;
        OwnedNetworkId = null;
        _nextInputSequence = 0;
    }
}
