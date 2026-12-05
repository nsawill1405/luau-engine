using LuauEngine.Scene;

namespace LuauEngine.Networking;

internal sealed class ClientSnapshotProcessor
{
    private readonly ClientManifestReconciler _manifestReconciler;
    private OwnedEntityPredictor? _predictor;
    private RemoteInterpolator? _interpolator;

    public ClientSnapshotProcessor(ClientManifestReconciler manifestReconciler)
    {
        ArgumentNullException.ThrowIfNull(manifestReconciler);
        _manifestReconciler = manifestReconciler;
    }

    public event Action<double>? PredictionCorrected;

    public double LastPredictionError { get; private set; }

    public double RenderTick => _interpolator?.RenderTick ?? 0.0;

    public void EnablePrediction(Action<Entity, ClientInputCommand> applyInput)
    {
        _predictor = new OwnedEntityPredictor(applyInput);
    }

    public void EnableInterpolation(InterpolationSettings settings)
    {
        _interpolator = new RemoteInterpolator(settings);
    }

    public void AdvanceInterpolation(double elapsedTicks, uint? ownedNetworkId)
    {
        _interpolator?.Advance(
            elapsedTicks,
            networkId => IsPredictedOwnedEntity(networkId, ownedNetworkId)
                ? null
                : _manifestReconciler.GetTransform(networkId));
    }

    public void ApplyPredictedInput(uint? ownedNetworkId, ClientInputCommand command)
    {
        if (_predictor == null || ownedNetworkId == null)
        {
            return;
        }

        var ownedEntity = _manifestReconciler.GetEntity(ownedNetworkId.Value);
        if (ownedEntity != null)
        {
            _predictor.Apply(ownedEntity.Value, command);
        }
    }

    // owner-authoritative entities the local client simulates must not be overwritten by the
    // host's view of them, so snapshots and interpolation skip these network ids entirely
    public Func<uint, bool>? SkipNetworkId { get; set; }

    public void HandleSnapshot(
        TransformSnapshot snapshot,
        uint? ownedNetworkId,
        IReadOnlyList<ClientInputCommand> pendingInputs)
    {
        var interpolatedEntries = new List<TransformSnapshotEntry>();
        if (_interpolator != null)
        {
            foreach (var entry in snapshot.Entries)
            {
                if (_manifestReconciler.GetTransform(entry.NetworkId) == null ||
                    IsPredictedOwnedEntity(entry.NetworkId, ownedNetworkId) ||
                    SkipNetworkId?.Invoke(entry.NetworkId) == true)
                {
                    continue;
                }

                interpolatedEntries.Add(entry);
            }
        }

        var firstInterpolatedSamples = new HashSet<uint>();
        if (_interpolator != null)
        {
            foreach (var entry in _interpolator.ReceiveSnapshot(snapshot, interpolatedEntries))
            {
                firstInterpolatedSamples.Add(entry.NetworkId);
            }
        }

        foreach (var entry in snapshot.Entries)
        {
            if (SkipNetworkId?.Invoke(entry.NetworkId) == true)
            {
                continue;
            }

            var transform = _manifestReconciler.GetTransform(entry.NetworkId);
            if (transform == null)
            {
                continue;
            }

            var isPredictedOwnedEntity = IsPredictedOwnedEntity(entry.NetworkId, ownedNetworkId);
            if (_interpolator != null && !isPredictedOwnedEntity)
            {
                if (firstInterpolatedSamples.Contains(entry.NetworkId))
                {
                    SnapTransform(transform, entry);
                }

                continue;
            }

            if (isPredictedOwnedEntity)
            {
                CorrectOwnedEntity(entry, transform, pendingInputs);
                continue;
            }

            SnapTransform(transform, entry);
        }
    }

    public void PruneInterpolationTargets(NetworkEntityManifest? manifest)
    {
        if (_interpolator == null || manifest == null)
        {
            return;
        }

        var networkIds = new HashSet<uint>();
        foreach (var binding in manifest.SceneBindings)
        {
            networkIds.Add(binding.NetworkId);
        }

        foreach (var entry in manifest.SpawnedEntities)
        {
            networkIds.Add(entry.NetworkId);
        }

        _interpolator.RetainOnly(networkIds);
    }

    public void ClearSession()
    {
        _interpolator?.Clear();
        LastPredictionError = 0.0;
    }

    private bool IsPredictedOwnedEntity(uint networkId, uint? ownedNetworkId)
    {
        return _predictor != null && ownedNetworkId == networkId;
    }

    private void CorrectOwnedEntity(
        TransformSnapshotEntry entry,
        TransformComponent transform,
        IReadOnlyList<ClientInputCommand> pendingInputs)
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
            pendingInputs);
        if (LastPredictionError > 1e-6)
        {
            PredictionCorrected?.Invoke(LastPredictionError);
        }
    }

    private static void SnapTransform(TransformComponent transform, TransformSnapshotEntry entry)
    {
        transform.Position = entry.Position;
        transform.RotationDegrees = entry.RotationDegrees;
        transform.Scale = entry.Scale;
    }
}
