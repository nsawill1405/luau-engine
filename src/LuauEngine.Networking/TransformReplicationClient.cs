using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed class TransformReplicationClient
{
    private const int MaxPendingInputs = 128;

    private readonly NetworkClient _client;
    private readonly ClientManifestReconciler _manifestReconciler;
    private readonly List<ClientInputCommand> _pendingInputs = new();
    private NetworkEntityManifest? _manifest;
    private OwnedEntityPredictor? _predictor;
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

    public event Action<double>? PredictionCorrected;

    public uint? LatestTick => _latestTick;

    public int? LocalPeerId { get; private set; }

    public uint? OwnedNetworkId { get; private set; }

    public uint? LastAcknowledgedInput { get; private set; }

    public double LastPredictionError { get; private set; }

    public IReadOnlyList<ClientInputCommand> PendingInputs => _pendingInputs;

    public void EnablePrediction(Action<Entity, ClientInputCommand> applyInput)
    {
        _predictor = new OwnedEntityPredictor(applyInput);
    }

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
        _pendingInputs.Add(command);
        while (_pendingInputs.Count > MaxPendingInputs)
        {
            _pendingInputs.RemoveAt(0);
        }

        if (_predictor != null && OwnedNetworkId != null)
        {
            var ownedEntity = _manifestReconciler.GetEntity(OwnedNetworkId.Value);
            if (ownedEntity != null)
            {
                _predictor.Apply(ownedEntity.Value, command);
            }
        }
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

        if (payload[0] != TransformReplicationMessages.SnapshotType)
        {
            return;
        }

        var snapshot = TransformSnapshotMessages.ReadSnapshot(payload);
        AcknowledgeInput(snapshot.LastProcessedInputSequence);
        if (!_manifestReconciler.HasWorld)
        {
            return;
        }

        foreach (var entry in snapshot.Entries)
        {
            var transform = _manifestReconciler.GetTransform(entry.NetworkId);
            if (transform == null)
            {
                continue;
            }

            if (_predictor != null && OwnedNetworkId == entry.NetworkId)
            {
                CorrectOwnedEntity(entry, transform);
                continue;
            }

            transform.Position = entry.Position;
            transform.RotationDegrees = entry.RotationDegrees;
            transform.Scale = entry.Scale;
        }

        _latestTick = snapshot.Tick;
        SnapshotApplied?.Invoke(snapshot.Tick);
    }

    private void CorrectOwnedEntity(TransformSnapshotEntry entry, TransformComponent transform)
    {
        var ownedEntity = _manifestReconciler.GetEntity(entry.NetworkId);
        if (ownedEntity == null || _predictor == null)
        {
            return;
        }

        LastPredictionError = _predictor.CorrectAndReplay(
            ownedEntity.Value,
            transform,
            entry,
            _pendingInputs);
        if (LastPredictionError > 1e-6)
        {
            PredictionCorrected?.Invoke(LastPredictionError);
        }
    }

    private void AcknowledgeInput(uint acknowledgedSequence)
    {
        if (acknowledgedSequence == 0)
        {
            return;
        }

        if (acknowledgedSequence > _nextInputSequence)
        {
            return;
        }

        var effectiveSequence = acknowledgedSequence;
        if (LastAcknowledgedInput != null && effectiveSequence <= LastAcknowledgedInput.Value)
        {
            return;
        }

        LastAcknowledgedInput = effectiveSequence;
        _pendingInputs.RemoveAll(command => command.Sequence <= effectiveSequence);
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
        _pendingInputs.Clear();
        LastAcknowledgedInput = null;
        LastPredictionError = 0.0;
        LocalPeerId = null;
        OwnedNetworkId = null;
        _nextInputSequence = 0;
    }
}
