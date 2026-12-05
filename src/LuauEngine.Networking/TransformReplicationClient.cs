using LuauEngine.Scene;

namespace LuauEngine.Networking;

public sealed partial class TransformReplicationClient
{
    private const int MaxPendingInputs = 128;

    private readonly INetworkClientTransport _client;
    private readonly ClientManifestReconciler _manifestReconciler;
    private readonly ClientSnapshotProcessor _snapshotProcessor;
    private readonly List<ClientInputCommand> _pendingInputs = new();
    private NetworkEntityManifest? _manifest;
    private uint? _latestTick;
    private uint _nextInputSequence;

    public TransformReplicationClient(INetworkClientTransport client)
        : this(client, new NetworkSpawnRegistry())
    {
    }

    public TransformReplicationClient(INetworkClientTransport client, NetworkSpawnRegistry spawnRegistry)
    {
        ArgumentNullException.ThrowIfNull(spawnRegistry);
        _client = client;
        _manifestReconciler = new ClientManifestReconciler(spawnRegistry);
        _snapshotProcessor = new ClientSnapshotProcessor(_manifestReconciler);
        _manifestReconciler.EntitySpawned += (entity, networkId) => EntitySpawned?.Invoke(entity, networkId);
        _manifestReconciler.EntityDestroyed += networkId => EntityDestroyed?.Invoke(networkId);
        _snapshotProcessor.PredictionCorrected += error => PredictionCorrected?.Invoke(error);
        _client.MessageReceived += HandleMessage;
        _client.Disconnected += reason => HandleDisconnected(reason);
    }

    public event Action<uint>? SnapshotApplied;

    public event Action<Entity, uint>? EntitySpawned;

    public event Action<uint>? EntityDestroyed;

    public event Action<double>? PredictionCorrected;

    public event Action<IReadOnlyDictionary<string, SharedStateValue>>? SharedStateReceived;

    // the host clamped an over-fast owner update; gameplay teleports the entity and rewrites velocity
    public event Action<OwnerCorrection>? OwnerCorrectionReceived;

    // synced script instance fields; clients store them for a possible migration, never apply them
    public event Action<IReadOnlyList<ScriptInstanceStateUpdate>>? ScriptStateReceived;

    public bool IsSessionReady { get; private set; }

    public event Action? SessionReady;

    public uint? LatestTick => _latestTick;

    public int? LocalPeerId { get; private set; }

    public uint? OwnedNetworkId { get; private set; }

    public uint? LastAcknowledgedInput { get; private set; }

    public double LastPredictionError => _snapshotProcessor.LastPredictionError;

    public double RenderTick => _snapshotProcessor.RenderTick;

    public IReadOnlyList<ClientInputCommand> PendingInputs => _pendingInputs;

    public void EnablePrediction(Action<Entity, ClientInputCommand> applyInput)
    {
        _snapshotProcessor.EnablePrediction(applyInput);
    }

    public void EnableInterpolation(InterpolationSettings settings)
    {
        _snapshotProcessor.EnableInterpolation(settings);
    }

    public void AdvanceInterpolation(double elapsedTicks)
    {
        _snapshotProcessor.AdvanceInterpolation(elapsedTicks, OwnedNetworkId);
    }

    // gameplay sets this so snapshots never overwrite entities the local client simulates itself
    public Func<uint, bool>? SkipSnapshotNetworkIds
    {
        get => _snapshotProcessor.SkipNetworkId;
        set => _snapshotProcessor.SkipNetworkId = value;
    }

    public Entity? GetEntityForNetworkId(uint networkId)
    {
        return _manifestReconciler.GetEntity(networkId);
    }

    public void AttachWorld(EcsWorld world)
    {
        _manifestReconciler.AttachWorld(world);
        _manifestReconciler.Reconcile(_manifest);
        _snapshotProcessor.PruneInterpolationTargets(_manifest);
        UpdateOwnedNetworkId();
        UpdateSessionReady();
    }

    public void SendInput(Vector3 movement, uint buttons = 0)
    {
        if (!_client.IsConnected)
        {
            throw new InvalidOperationException("The network client is not connected.");
        }

        if (!InputMovement.IsFinite(movement))
        {
            throw new ArgumentException("Input movement must be finite.", nameof(movement));
        }

        if (!NetworkButtons.IsValid(buttons))
        {
            throw new ArgumentException("Input buttons carry unknown bits.", nameof(buttons));
        }

        _nextInputSequence++;
        var command = new ClientInputCommand(_nextInputSequence, InputMovement.Clamp(movement)) { Buttons = buttons };
        _client.SendSequenced(TransformReplicationMessages.WriteInputCommand(command));
        _pendingInputs.Add(command);
        while (_pendingInputs.Count > MaxPendingInputs)
        {
            _pendingInputs.RemoveAt(0);
        }

        _snapshotProcessor.ApplyPredictedInput(OwnedNetworkId, command);
    }

    private void HandleMessage(byte[] payload)
    {
        if (payload.Length == 0)
        {
            return;
        }

        if (payload[0] == SharedStateMessages.MessageType)
        {
            SharedStateReceived?.Invoke(SharedStateMessages.Read(payload));
            return;
        }

        if (payload[0] == ScriptStateMessages.MessageType)
        {
            ScriptStateReceived?.Invoke(ScriptStateMessages.Read(payload));
            return;
        }

        if (TryHandleMigrationMessage(payload))
        {
            return;
        }

        if (payload[0] == TransformReplicationMessages.EntityManifestType)
        {
            _manifest = EntityManifestMessages.ReadEntityManifest(payload);
            _manifestReconciler.Reconcile(_manifest);
            _snapshotProcessor.PruneInterpolationTargets(_manifest);
            UpdateOwnedNetworkId();
            UpdateSessionReady();
            return;
        }

        if (payload[0] == TransformReplicationMessages.WelcomeType)
        {
            LocalPeerId = TransformReplicationMessages.ReadWelcome(payload);
            UpdateOwnedNetworkId();
            UpdateSessionReady();
            return;
        }

        if (payload[0] == OwnerStateMessages.OwnerCorrectionType)
        {
            OwnerCorrection correction = OwnerStateMessages.ReadOwnerCorrection(payload);
            OwnerCorrectionReceived?.Invoke(correction);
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

        _snapshotProcessor.HandleSnapshot(snapshot, OwnedNetworkId, _pendingInputs);
        _latestTick = snapshot.Tick;
        SnapshotApplied?.Invoke(snapshot.Tick);
    }

    private void AcknowledgeInput(uint acknowledgedSequence)
    {
        if (acknowledgedSequence == 0 || acknowledgedSequence > _nextInputSequence)
        {
            return;
        }

        if (LastAcknowledgedInput != null && acknowledgedSequence <= LastAcknowledgedInput.Value)
        {
            return;
        }

        LastAcknowledgedInput = acknowledgedSequence;
        _pendingInputs.RemoveAll(command => command.Sequence <= acknowledgedSequence);
    }

    private void UpdateSessionReady()
    {
        var isReady = _client.IsConnected &&
            LocalPeerId != null &&
            _manifest != null &&
            _manifestReconciler.HasWorld;
        if (isReady == IsSessionReady)
        {
            return;
        }

        IsSessionReady = isReady;
        if (isReady)
        {
            SessionReady?.Invoke();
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

    private void HandleDisconnected(NetworkDisconnectReason reason)
    {
        var keepWorld = BeginMigrationIfHostLost(reason);
        if (!keepWorld)
        {
            _manifestReconciler.ClearSession();
        }

        _snapshotProcessor.ClearSession();
        _manifest = null;
        _pendingInputs.Clear();
        LastAcknowledgedInput = null;
        LocalPeerId = null;
        OwnedNetworkId = null;
        IsSessionReady = false;
        _nextInputSequence = 0;
        RaiseMigrationRequested();
    }
}
